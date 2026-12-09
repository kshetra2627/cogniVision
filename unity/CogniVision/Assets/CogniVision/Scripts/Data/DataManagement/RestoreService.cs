using System;
using System.IO;
using System.Text;
using Microsoft.Data.Sqlite;
using CogniVision.Security;
using CogniVision.Data.Repositories;

namespace CogniVision.Data.DataManagement
{
    /// <summary>SPEC.md section 17.7 [v2.8] "Restore protocol with a marker that is never
    /// moved": the 7 numbered steps, admin only, typed confirmation (enforced by the
    /// caller/UI; role is re-checked here too as defense in depth, same pattern as every
    /// other Step 15 service).</summary>
    public static class RestoreService
    {
        public sealed class RestoreOutcome
        {
            public bool Success;
            public string ErrorMessage;
            public string FailedAtStep;
        }

        /// <summary>auditConnectionOnCurrentDb: a connection to the CURRENT (pre-restore)
        /// database, used to log "restore_started" before anything is touched. It is
        /// disposed by the caller, not here, since the caller owns the app's live connection
        /// lifecycle. adminUsername identifies which portable-keystore account entry to
        /// unwrap the MK with (the admin must know which account they are typing the
        /// password for, same as any other login).</summary>
        public static RestoreOutcome Execute(
            string appRootDir, string dataDir, string backupFolderPath,
            string adminUsername, string unlockPasswordOrRecoveryKey, bool isRecoveryKey,
            Role role, SqliteConnection auditConnectionOnCurrentDb, string actor, long nowUtcMs)
        {
            if (role != Role.Admin)
            {
                if (auditConnectionOnCurrentDb != null)
                {
                    AuditEventRepository.InsertFinalFileOp(auditConnectionOnCurrentDb, Guid.NewGuid().ToString(), null, nowUtcMs, actor, "authorization_denied", "backup", null, "failure", SecureAction.RestoreBackup.ToString());
                }
                throw new AuthorizationDeniedException(role, SecureAction.RestoreBackup);
            }

            string operationId = Guid.NewGuid().ToString();
            if (auditConnectionOnCurrentDb != null)
            {
                AuditEventRepository.InsertStartedFileOp(auditConnectionOnCurrentDb, Guid.NewGuid().ToString(), operationId, nowUtcMs, actor, "restore_started", "backup", null);
            }

            string markerPath = Path.Combine(appRootDir, "restore_state.json"); // allow-literal: SPEC 17.7 exact fixed marker file name
            string preRestoreFolderName = $"pre_restore_{nowUtcMs}"; // allow-literal: SPEC 17.7 exact folder-name pattern
            string preRestorePath = Path.Combine(appRootDir, preRestoreFolderName);
            byte[] mk = null;

            try
            {
                // Step 1: verify the backup opens with the unlocked MK.
                mk = UnwrapPortableKeystoreMk(backupFolderPath, adminUsername, unlockPasswordOrRecoveryKey, isRecoveryKey);
                string keyHex = BytesToHex(mk);
                string backupDbPath = Path.Combine(backupFolderPath, BackupService.DbFileName);
                using (EncryptedConnection.Open(backupDbPath, keyHex, isWriter: false)) { }

                // Step 2: write marker, step = started.
                var marker = new RestoreMarker { OperationId = operationId, BackupFolderPath = backupFolderPath, PreRestoreFolderName = preRestoreFolderName, Step = RestoreSteps.Started };
                RestoreMarker.WriteAtomic(markerPath, marker);

                // Step 3: rename data_dir -> pre_restore_<timestamp>.
                Directory.Move(dataDir, preRestorePath);
                marker.Step = RestoreSteps.MovedAside;
                RestoreMarker.WriteAtomic(markerPath, marker);

                // Step 4: copy the backup into a new data_dir.
                Directory.CreateDirectory(dataDir);
                File.Copy(backupDbPath, Path.Combine(dataDir, BackupService.DbFileName));
                marker.Step = RestoreSteps.Copied;
                RestoreMarker.WriteAtomic(markerPath, marker);

                // Step 5: re-protect the keystore with DPAPI for the current account.
                string portableKeystoreJson = File.ReadAllText(Path.Combine(backupFolderPath, BackupService.PortableKeystoreFileName));
                byte[] dpapiProtected = DpapiProtector.Protect(Encoding.UTF8.GetBytes(portableKeystoreJson));
                File.WriteAllBytes(Path.Combine(dataDir, "keystore.dat"), dpapiProtected); // allow-literal: SPEC 17.3 exact fixed keystore file name
                marker.Step = RestoreSteps.Rekeyed;
                RestoreMarker.WriteAtomic(markerPath, marker);

                // Step 6: open the database and run the integrity checks.
                string newDbPath = Path.Combine(dataDir, BackupService.DbFileName);
                using (var check = EncryptedConnection.Open(newDbPath, keyHex, isWriter: true))
                {
                    RunIntegrityChecks(check);
                }
                marker.Step = RestoreSteps.Verified;
                RestoreMarker.WriteAtomic(markerPath, marker);

                // Step 7: delete the marker.
                RestoreMarker.Delete(markerPath);

                using (var newConnectionForAudit = EncryptedConnection.Open(newDbPath, keyHex, isWriter: true))
                {
                    AuditEventRepository.InsertFinalFileOp(newConnectionForAudit, Guid.NewGuid().ToString(), operationId, nowUtcMs, actor, "backup_restore", "backup", null, "success", null);
                }

                return new RestoreOutcome { Success = true };
            }
            catch (Exception e)
            {
                string failedAtStep = RestoreMarker.ReadIfExists(markerPath)?.Step ?? "before_marker_written";
                return new RestoreOutcome { Success = false, ErrorMessage = e.Message, FailedAtStep = failedAtStep };
            }
            finally
            {
                if (mk != null) System.Security.Cryptography.CryptographicOperations.ZeroMemory(mk);
            }
        }

        private static void RunIntegrityChecks(SqliteConnection connection)
        {
            ExecCheck(connection, "PRAGMA cipher_integrity_check;");
            ExecCheck(connection, "PRAGMA integrity_check;");
        }

        private static void ExecCheck(SqliteConnection connection, string sql)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                string value = reader.GetString(0);
                if (!string.Equals(value, "ok", StringComparison.OrdinalIgnoreCase)) // allow-literal: SQLite's own fixed "ok" sentinel for a passing integrity_check
                {
                    throw new InvalidOperationException($"{sql} reported: {value}");
                }
            }
        }

        private static byte[] UnwrapPortableKeystoreMk(string backupFolderPath, string adminUsername, string password, bool isRecoveryKey)
        {
            string json = File.ReadAllText(Path.Combine(backupFolderPath, BackupService.PortableKeystoreFileName));
            var keystore = KeystoreData.FromJson(CogniVision.Core.Json.JsonValue.Parse(json));

            if (isRecoveryKey)
            {
                return KeystoreService.UseRecoveryKey(keystore, password);
            }

            var account = keystore.FindAccount(adminUsername);
            if (account == null)
            {
                throw new CryptoCvAe1.CvAe1Exception();
            }
            return CryptoCvAe1.UnwrapMkWithPassword(FromHex(account.WrappedMkHex), password);
        }

        private static string BytesToHex(byte[] bytes) => BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();

        private static byte[] FromHex(string hex)
        {
            var bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++)
            {
                bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16); // allow-literal: hexadecimal base, not a tunable value
            }
            return bytes;
        }
    }
}
