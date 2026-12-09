using System;
using System.IO;
using System.Text;
using Microsoft.Data.Sqlite;
using CogniVision.Security;
using CogniVision.Data.Repositories;

namespace CogniVision.Data.DataManagement
{
    /// <summary>SPEC.md section 17.7 "Backup / restore". A backup folder
    /// cognivision_backup_&lt;timestamp&gt;/ containing the database (online SQLite backup,
    /// re-opened with the same MK -- "a SQLCipher-supported method (online backup...)") and
    /// the portable keystore ("the inner keystore without the DPAPI layer" -- the already
    /// password/recovery-wrapped KeystoreData, serialized as-is; DPAPI is only ever the
    /// OUTER layer applied when the live keystore.dat is saved, so the in-memory KeystoreData
    /// this method is given is already in portable form).</summary>
    public static class BackupService
    {
        public const string DbFileName = "cognivision.db"; // allow-literal: fixed backup-folder file name, not a tunable value
        public const string PortableKeystoreFileName = "keystore_portable.json"; // allow-literal: fixed backup-folder file name

        public sealed class BackupOutcome
        {
            public bool Success;
            public string BackupFolderPath;
            public string ErrorMessage;
        }

        /// <summary>Any clinician or admin may create a backup (SPEC 17.5 permission
        /// table).</summary>
        public static BackupOutcome CreateBackup(
            SqliteConnection sourceConnection, string keyHex, KeystoreData keystore,
            string backupRootDir, Role role, string actor, long nowUtcMs)
        {
            AuthorizationGate.Require(sourceConnection, role, SecureAction.CreateBackup, actor, nowUtcMs, "backup", null);

            string operationId = Guid.NewGuid().ToString();
            AuditEventRepository.InsertStartedFileOp(sourceConnection, Guid.NewGuid().ToString(), operationId, nowUtcMs, actor, "backup_started", "backup", null);

            string folderName = $"cognivision_backup_{nowUtcMs}"; // allow-literal: SPEC 17.7 exact folder-name pattern
            string folderPath = Path.Combine(backupRootDir, folderName);

            try
            {
                Directory.CreateDirectory(folderPath);
                string dbCopyPath = Path.Combine(folderPath, DbFileName);

                using (var destConnection = EncryptedConnection.Open(dbCopyPath, keyHex, isWriter: false))
                {
                    sourceConnection.BackupDatabase(destConnection);
                }

                // SPEC 17.7: "Verify after writing: the backup database opens with the MK
                // and fails without it."
                using (var verifyWithKey = EncryptedConnection.Open(dbCopyPath, keyHex, isWriter: false))
                {
                    // Opening alone already runs the "SELECT count(*) FROM sqlite_master"
                    // key-verification step inside EncryptedConnection.Open.
                }
                AssertOpenFailsWithWrongKey(dbCopyPath, keyHex);

                string keystoreJson = keystore.ToJson().Serialize();
                File.WriteAllText(Path.Combine(folderPath, PortableKeystoreFileName), keystoreJson, Encoding.UTF8);

                AuditEventRepository.InsertFinalFileOp(sourceConnection, Guid.NewGuid().ToString(), operationId, nowUtcMs, actor, "backup_create", "backup", null, "success", folderName);

                return new BackupOutcome { Success = true, BackupFolderPath = folderPath };
            }
            catch (Exception e)
            {
                AuditEventRepository.InsertFinalFileOp(sourceConnection, Guid.NewGuid().ToString(), operationId, nowUtcMs, actor, "backup_create", "backup", null, "failure", e.GetType().Name);
                return new BackupOutcome { Success = false, ErrorMessage = e.Message };
            }
        }

        private static void AssertOpenFailsWithWrongKey(string dbPath, string correctKeyHex)
        {
            string wrongKeyHex = FlipFirstHexChar(correctKeyHex);
            bool openedWithWrongKey;
            try
            {
                using (EncryptedConnection.Open(dbPath, wrongKeyHex, isWriter: false)) { }
                openedWithWrongKey = true;
            }
            catch (SqliteException)
            {
                openedWithWrongKey = false;
            }

            if (openedWithWrongKey)
            {
                throw new InvalidOperationException("Backup verification failed: the backup database opened with an incorrect key.");
            }
        }

        private static string FlipFirstHexChar(string hex)
        {
            char first = hex[0];
            char flipped = first == '0' ? '1' : '0'; // allow-literal: arbitrary single hex digit flip for a negative verification check, not a tunable value
            return flipped + hex.Substring(1);
        }
    }
}
