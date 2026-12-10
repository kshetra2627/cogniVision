using System;
using System.IO;
using System.Text;
using Microsoft.Data.Sqlite;
using CogniVision.Core.Json;

namespace CogniVision.Data.ConfigIntegrity
{
    /// <summary>SPEC.md section 17.8: "One authoritative folder: the app reads these files
    /// only from &lt;data_dir&gt;/config/ (and &lt;data_dir&gt;/strings/, &lt;data_dir&gt;/
    /// profiles/). On first run, the shipped defaults from StreamingAssets are copied there
    /// and approved. Files in StreamingAssets are never read after setup." The glue between
    /// the already-built `ConfigIntegrityService` (hash/compare only) and a real data
    /// folder -- nothing called this until Step 13b needed a real, non-test-gated session
    /// to actually load a real config from a real data_dir.</summary>
    public sealed class ConfigIntegrityException : Exception
    {
        public ConfigIntegrityException(string relativePath)
            : base($"Protected config file changed since it was approved: \"{relativePath}\". Settings files must match the admin-approved versions (SPEC 17.8).") { } // allow-literal: SPEC section citation in a fixed, non-identifying message
    }

    public static class ProtectedConfigLoader
    {
        /// <summary>relativePath is e.g. "config/assessment_laptop.json",
        /// "profiles/laptop_display_default.json", "strings/en.json" -- always under
        /// dataDir, mirroring the same relative layout StreamingAssets already uses.</summary>
        public static JsonValue LoadOrInitialize(
            SqliteConnection connection, string dataDir, string streamingAssetsDir, string relativePath,
            string approvedByUsername, long nowUtcMs)
        {
            string dataPath = Path.Combine(dataDir, relativePath);
            if (!File.Exists(dataPath))
            {
                string shippedPath = Path.Combine(streamingAssetsDir, relativePath);
                Directory.CreateDirectory(Path.GetDirectoryName(dataPath));
                File.Copy(shippedPath, dataPath);

                byte[] shippedBytes = File.ReadAllBytes(dataPath);
                ConfigIntegrityService.Approve(connection, relativePath, shippedBytes, approvedByUsername, nowUtcMs);
            }

            byte[] currentBytes = File.ReadAllBytes(dataPath);
            var tamperResult = ConfigIntegrityService.CheckForTamper(connection, relativePath, currentBytes);

            switch (tamperResult.Status)
            {
                case TamperCheckStatus.Matches:
                    break;
                case TamperCheckStatus.NoApprovedVersionYet:
                    // PROVISIONAL (DECISIONS.md "Step 13b"): SPEC does not say what happens if
                    // the approval record is missing for a file that already exists on disk
                    // (only the fresh-install case, handled above). Self-heals by approving
                    // the file as found, rather than blocking startup with no admin present
                    // to approve it.
                    ConfigIntegrityService.Approve(connection, relativePath, currentBytes, approvedByUsername, nowUtcMs);
                    break;
                case TamperCheckStatus.Tampered:
                case TamperCheckStatus.ApprovedRecordDamaged:
                    throw new ConfigIntegrityException(relativePath);
            }

            return JsonValue.Parse(Encoding.UTF8.GetString(currentBytes));
        }
    }
}
