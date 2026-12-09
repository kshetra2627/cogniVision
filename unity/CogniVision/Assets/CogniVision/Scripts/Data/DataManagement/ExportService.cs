using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;
using CogniVision.Core.Strings;
using CogniVision.Security;
using CogniVision.Data.Repositories;

namespace CogniVision.Data.DataManagement
{
    /// <summary>SPEC.md section 17.7 "Export". Builds the ZIP (sessions/trials/events/
    /// gameplay_sessions/gameplay_events CSVs + per-session reports/&lt;id&gt;.json/.png +
    /// README.txt), then either wraps it as a CVX1 encrypted export (any clinician) or
    /// writes it as plaintext to a destination the admin picked (admin only, typed
    /// confirmation, SPEC 17.7 "Plaintext export [v2.7 exact]"). SPEC 17.6: "assembled in
    /// memory and written directly to their destination; nothing is staged in a temp
    /// folder" -- the ZIP is built entirely in a MemoryStream, never on disk, until the one
    /// final WriteAllBytes.</summary>
    public static class ExportService
    {
        // Step 13 added strings/en.json's "export.disclaimer" key with this exact sentence;
        // this constant now exists only as the fallback BuildReadmeText uses when no
        // StringTable is supplied (kept so existing direct callers of BuildExportZipBytes
        // need not all be updated at once), never as the normal path.
        public const string ResearchUseDisclaimer =
            "For research/screening-support use only; not a substitute for clinical visual-field testing."; // allow-literal: matches strings/en.json's export.disclaimer exactly (fallback path only, see summary above)

        // TODO(orchestrator): needs strings/en.json key "export.plaintext_warning_1" -- SPEC
        // 17.7 step 1's exact warning sentence.
        public const string PlaintextWarningText =
            "This file will NOT be encrypted. Anyone who gets the file can read these assessment records. You are responsible for storing it safely and deleting it when no longer needed."; // allow-literal: PROVISIONAL placeholder for a missing strings/en.json key, see DECISIONS.md

        // TODO(orchestrator): needs strings/en.json key "export.plaintext_warning_2" -- SPEC
        // 17.7 [v2.8]'s exact "always shown" sentence.
        public const string PlaintextAlwaysShownWarningText =
            "This folder may still be synced or backed up by other software."; // allow-literal: PROVISIONAL placeholder for a missing strings/en.json key, see DECISIONS.md

        /// <summary>SPEC 17.5/17.7 exact typed phrase the admin must type for a plaintext
        /// export -- a protocol literal like the recovery-key alphabet or "x'hex'" elsewhere
        /// in this codebase, not ordinary UI copy, so it does not go through the string
        /// table.</summary>
        public const string PlaintextTypedConfirmationPhrase = "EXPORT PLAINTEXT"; // allow-literal: SPEC 17.5/17.7 exact required typed phrase, a protocol constant

        public sealed class ExportOutcome
        {
            public bool Success;
            public string FilePath;
            public int PatientCount;
            public int SessionCount;
            public string ErrorMessage;
        }

        public sealed class PlaintextDestinationRefusedException : Exception
        {
            public readonly CloudSyncFolderDetector.RefusalReason Reason;
            public PlaintextDestinationRefusedException(CloudSyncFolderDetector.RefusalReason reason)
                : base($"Destination folder refused: {reason.Detail}") { Reason = reason; }
        }

        public sealed class PlaintextConfirmationPhraseMismatchException : Exception
        {
            public PlaintextConfirmationPhraseMismatchException()
                : base($"Typed confirmation did not match \"{PlaintextTypedConfirmationPhrase}\".") { }
        }

        public sealed class ExportPasswordMismatchException : Exception
        {
            public ExportPasswordMismatchException() : base("The two export passwords did not match.") { }
        }

        public sealed class ExportPasswordTooShortException : Exception
        {
            public ExportPasswordTooShortException()
                : base($"Export password must be at least {SecurityConstants.MinPasswordLength} characters.") { }
        }

        /// <summary>Builds the export ZIP's bytes in memory. SPEC 17.7: "Every exported
        /// reports/&lt;session_id&gt;.json already carries that session's own screening
        /// block (section 16.2), unchanged" -- report_json is copied verbatim, never
        /// touched. The visit-level result addition (same bullet's last sentence) is
        /// intentionally NOT done here: it must call "the exact same shared function the
        /// dashboard uses" (SPEC 18.5 "[v2.13] One function, every surface") and that shared
        /// function does not exist in this worktree yet (it is Step 13's, built on a
        /// different parallel line/branch) -- adding a separate ad hoc visit computation
        /// here would violate the "never re-derived" rule more than omitting it does.
        /// [Step 15, 2026-12-10] Still true for THIS method: `CogniVision.Data` cannot
        /// reference `CogniVision.Analysis` (the reverse reference already exists, so this
        /// would be circular). `augmentReportJson`, when supplied, is called with each
        /// session's raw stored report_json and may return an augmented copy (e.g. with a
        /// "visit_screening" field added) -- the actual computation lives in
        /// `CogniVision.Session`, which can see both assemblies, not here. See
        /// `ExportVisitScreeningAugmenter` and `docs/DECISIONS.md` "Step 15".</summary>
        public static byte[] BuildExportZipBytes(
            SqliteConnection connection, IReadOnlyList<string> sessionIds, out int patientCount,
            StringTable strings = null, Func<string, string, string> augmentReportJson = null)
        {
            var distinctPatientIds = ResolvePatientIds(connection, sessionIds);
            patientCount = distinctPatientIds.Count;

            using var memory = new MemoryStream();
            using (var zip = new ZipArchive(memory, ZipArchiveMode.Create, true))
            {
                WriteZipTextEntry(zip, "sessions.csv", CsvTableExporter.ExportByIdList(connection, "Session", "session_id", sessionIds));
                WriteZipTextEntry(zip, "trials.csv", CsvTableExporter.ExportByIdList(connection, "Trial", "session_id", sessionIds));
                WriteZipTextEntry(zip, "events.csv", CsvTableExporter.ExportByIdList(connection, "SessionEvent", "session_id", sessionIds));
                WriteZipTextEntry(zip, "gameplay_sessions.csv", CsvTableExporter.ExportByIdList(connection, "GameplaySession", "assessment_session_id", sessionIds));
                WriteZipTextEntry(zip, "gameplay_events.csv", CsvTableExporter.ExportByIdList(connection, "GameplayEvent", "session_id", sessionIds));

                foreach (var sessionId in sessionIds)
                {
                    string reportJson = SessionReportRepository.GetReportJson(connection, sessionId);
                    if (reportJson != null)
                    {
                        if (augmentReportJson != null) reportJson = augmentReportJson(sessionId, reportJson);
                        WriteZipTextEntry(zip, $"reports/{sessionId}.json", reportJson);
                    }

                    byte[] png = GetDetectionMapPng(connection, sessionId);
                    if (png != null)
                    {
                        WriteZipBinaryEntry(zip, $"reports/{sessionId}.png", png);
                    }
                }

                WriteZipTextEntry(zip, "README.txt", BuildReadmeText(strings));
            }

            return memory.ToArray();
        }

        /// <summary>SPEC 17.7 encrypted export: "export password (twice, minimum length) ->
        /// &lt;timestamp&gt;.cvx, a CVX1 blob." Audit "export_encrypted". Any clinician or
        /// admin may call this (SPEC 17.5 permission table).</summary>
        public static ExportOutcome CreateEncryptedExport(
            SqliteConnection connection, Role role, IReadOnlyList<string> sessionIds,
            string password, string passwordConfirm, string destinationFolder,
            string actor, long nowUtcMs,
            StringTable strings = null, Func<string, string, string> augmentReportJson = null)
        {
            AuthorizationGate.Require(connection, role, SecureAction.EncryptedExport, actor, nowUtcMs, "export", null);

            if (password != passwordConfirm) throw new ExportPasswordMismatchException();
            if (password == null || password.Length < SecurityConstants.MinPasswordLength) throw new ExportPasswordTooShortException();

            string operationId = Guid.NewGuid().ToString();
            AuditEventRepository.InsertStartedFileOp(connection, Guid.NewGuid().ToString(), operationId, nowUtcMs, actor, "export_started", "export", null);

            try
            {
                byte[] zipBytes = BuildExportZipBytes(connection, sessionIds, out int patientCount, strings, augmentReportJson);

                var salt = new byte[SecurityConstants.SaltBytes];
                using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
                var (ke, km) = CryptoCvAe1.DeriveKeysFromPassword(password, salt, SecurityConstants.Pbkdf2Iterations);
                byte[] blob;
                try
                {
                    blob = CryptoCvAe1.Encrypt(CryptoCvAe1.MagicExport, ke, km, salt, SecurityConstants.Pbkdf2Iterations, zipBytes);
                }
                finally
                {
                    CryptographicOperations.ZeroMemory(ke);
                    CryptographicOperations.ZeroMemory(km);
                }

                Directory.CreateDirectory(destinationFolder);
                string fileName = $"{nowUtcMs}.cvx"; // allow-literal: SPEC 17.7 exact "<timestamp>.cvx" naming, never a patient code
                string path = Path.Combine(destinationFolder, fileName);
                File.WriteAllBytes(path, blob);

                string detail = $"patients={patientCount};sessions={sessionIds.Count}";
                AuditEventRepository.InsertFinalFileOp(connection, Guid.NewGuid().ToString(), operationId, nowUtcMs, actor, "export_encrypted", "export", null, "success", detail);

                return new ExportOutcome { Success = true, FilePath = path, PatientCount = patientCount, SessionCount = sessionIds.Count };
            }
            catch (Exception e)
            {
                AuditEventRepository.InsertFinalFileOp(connection, Guid.NewGuid().ToString(), operationId, nowUtcMs, actor, "export_encrypted", "export", null, "failure", e.GetType().Name);
                return new ExportOutcome { Success = false, ErrorMessage = e.Message };
            }
        }

        /// <summary>SPEC 17.7 plaintext export [v2.7 exact], admin only. Audit
        /// "export_plaintext" with "outcome and counts only... no patient codes, contents or
        /// path."</summary>
        public static ExportOutcome CreatePlaintextExport(
            SqliteConnection connection, Role role, IReadOnlyList<string> sessionIds,
            string destinationFolder, string appDataDir, string typedConfirmation,
            string actor, long nowUtcMs,
            StringTable strings = null, Func<string, string, string> augmentReportJson = null)
        {
            AuthorizationGate.Require(connection, role, SecureAction.PlaintextExport, actor, nowUtcMs, "export", null);

            if (typedConfirmation != PlaintextTypedConfirmationPhrase) throw new PlaintextConfirmationPhraseMismatchException();

            var refusal = CloudSyncFolderDetector.CheckRefused(destinationFolder, appDataDir);
            if (refusal != null) throw new PlaintextDestinationRefusedException(refusal);

            string operationId = Guid.NewGuid().ToString();
            AuditEventRepository.InsertStartedFileOp(connection, Guid.NewGuid().ToString(), operationId, nowUtcMs, actor, "export_started", "export", null);

            try
            {
                byte[] zipBytes = BuildExportZipBytes(connection, sessionIds, out int patientCount, strings, augmentReportJson);

                Directory.CreateDirectory(destinationFolder);
                string fileName = $"{nowUtcMs}.zip"; // allow-literal: SPEC 17.7 "never contain patient codes" naming rule, timestamp-only
                string path = Path.Combine(destinationFolder, fileName);
                File.WriteAllBytes(path, zipBytes);

                // SPEC 17.7 item 5: "outcome and counts only... no patient codes, contents or
                // path" -- the detail string below deliberately never includes `path`.
                string detail = $"patients={patientCount};sessions={sessionIds.Count}";
                AuditEventRepository.InsertFinalFileOp(connection, Guid.NewGuid().ToString(), operationId, nowUtcMs, actor, "export_plaintext", "export", null, "success", detail);

                return new ExportOutcome { Success = true, FilePath = path, PatientCount = patientCount, SessionCount = sessionIds.Count };
            }
            catch (Exception e)
            {
                AuditEventRepository.InsertFinalFileOp(connection, Guid.NewGuid().ToString(), operationId, nowUtcMs, actor, "export_plaintext", "export", null, "failure", e.GetType().Name);
                return new ExportOutcome { Success = false, ErrorMessage = e.Message };
            }
        }

        private static List<string> ResolvePatientIds(SqliteConnection connection, IReadOnlyList<string> sessionIds)
        {
            var result = new List<string>();
            if (sessionIds.Count == 0) return result;

            using var cmd = connection.CreateCommand();
            var paramNames = new List<string>();
            for (int i = 0; i < sessionIds.Count; i++)
            {
                string p = $"$id{i}";
                paramNames.Add(p);
                cmd.Parameters.AddWithValue(p, sessionIds[i]);
            }
            cmd.CommandText = $"SELECT DISTINCT patient_id FROM Session WHERE session_id IN ({string.Join(",", paramNames)});";
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) result.Add(reader.GetString(0));
            return result;
        }

        private static byte[] GetDetectionMapPng(SqliteConnection connection, string sessionId)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT detection_map_png FROM SessionReport WHERE session_id = $id;";
            cmd.Parameters.AddWithValue("$id", sessionId);
            var result = cmd.ExecuteScalar();
            return result as byte[];
        }

        private static string BuildReadmeText(StringTable strings)
        {
            var sb = new StringBuilder();
            sb.AppendLine("CogniVision: Space Escape -- export README");
            sb.AppendLine();
            sb.AppendLine(strings != null ? strings.GetRaw("export.disclaimer") : ResearchUseDisclaimer);
            sb.AppendLine();
            sb.AppendLine("sessions.csv, trials.csv, events.csv, gameplay_sessions.csv, gameplay_events.csv: one row per database row.");
            sb.AppendLine("reports/<session_id>.json: that session's full stored report, exactly as generated.");
            sb.AppendLine("reports/<session_id>.png: that session's detection map image, where one was generated.");
            return sb.ToString();
        }

        private static void WriteZipTextEntry(ZipArchive zip, string entryName, string content)
        {
            WriteZipBinaryEntry(zip, entryName, Encoding.UTF8.GetBytes(content));
        }

        private static void WriteZipBinaryEntry(ZipArchive zip, string entryName, byte[] content)
        {
            var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
            using var entryStream = entry.Open();
            entryStream.Write(content, 0, content.Length);
        }
    }
}
