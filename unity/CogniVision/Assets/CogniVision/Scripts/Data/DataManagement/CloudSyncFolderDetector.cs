using System;
using System.IO;

namespace CogniVision.Data.DataManagement
{
    /// <summary>SPEC.md section 17.7 plaintext export [v2.7 exact]: "The app refuses temp
    /// folders, the app's own data folder and cloud-synced folders it can detect (OneDrive,
    /// Google Drive, Dropbox paths). [v2.8] Detection cannot recognize every synced or
    /// automatically backed-up location, so the warning and the typed confirmation are
    /// always shown, even when the folder passes these checks." This class implements the
    /// best-effort detection half; the always-shown-warning half is the caller's UI
    /// responsibility (never skipped regardless of what this returns).</summary>
    public static class CloudSyncFolderDetector
    {
        // PROVISIONAL (DECISIONS.md): SPEC names "OneDrive, Google Drive, Dropbox" as
        // examples, not an exhaustive list or exact path shape; matching on the folder-name
        // segment (case-insensitive) is the most defensible best-effort heuristic without a
        // registry/API lookup, consistent with "cannot recognize every... location".
        private static readonly string[] CloudSyncFolderNameNeedles =
        {
            "onedrive", "google drive", "googledrive", "dropbox",
        };

        public sealed class RefusalReason
        {
            public readonly string Code; // "temp_folder" / "app_data_folder" / "cloud_sync_detected"
            public readonly string Detail;
            public RefusalReason(string code, string detail) { Code = code; Detail = detail; }
        }

        /// <summary>Returns null if the folder is allowed; otherwise the specific reason it
        /// is refused. appDataDir is this app's own data folder (never a valid export
        /// destination, SPEC 17.6 "no temp files... containing [patient data]").</summary>
        public static RefusalReason CheckRefused(string destinationFolder, string appDataDir)
        {
            if (string.IsNullOrWhiteSpace(destinationFolder))
            {
                return new RefusalReason("no_destination", "No destination folder was chosen.");
            }

            string full = Path.GetFullPath(destinationFolder);
            string tempFull = Path.GetFullPath(Path.GetTempPath());
            string appDataFull = Path.GetFullPath(appDataDir);

            if (IsUnderOrEqual(full, tempFull))
            {
                return new RefusalReason("temp_folder", "This is a temporary-files folder.");
            }
            if (IsUnderOrEqual(full, appDataFull))
            {
                return new RefusalReason("app_data_folder", "This is the app's own data folder.");
            }

            foreach (var needle in CloudSyncFolderNameNeedles)
            {
                if (full.ToLowerInvariant().Contains(needle))
                {
                    return new RefusalReason("cloud_sync_detected", $"This folder's path mentions \"{needle}\", a cloud-sync service.");
                }
            }

            return null;
        }

        private static bool IsUnderOrEqual(string candidate, string root)
        {
            string c = candidate.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string r = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return string.Equals(c, r, StringComparison.OrdinalIgnoreCase)
                || c.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
    }
}
