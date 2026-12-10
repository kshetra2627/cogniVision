using System;
using System.IO;

namespace CogniVision.Data.DataManagement
{
    /// <summary>SPEC.md section 17.7 [v2.8]: "On startup, if the marker exists, the app
    /// finishes or undoes the restore before anything else." Pure file-system logic (no DB
    /// connection needed -- the marker lives outside &lt;data_dir&gt; precisely so this can
    /// run before any database is opened).</summary>
    public static class StartupRecovery
    {
        public sealed class RecoveryOutcome
        {
            public bool MarkerFound;
            public bool RolledBack;
            public bool Completed;
            public string Detail;
        }

        /// <summary>Thrown when a rollback rename itself fails -- SPEC: "the app does not
        /// start normally; it shows the exact folder names and points to the manual steps in
        /// /docs/backup_restore_howto.md."</summary>
        public sealed class RollbackFailedException : Exception
        {
            // SPEC 17.7 explicitly wants the exact folder names shown to the admin for
            // manual recovery -- kept here as properties the recovery-dialog UI reads and
            // displays deliberately. SPEC 17.6 still applies to the generic .Message text
            // (these paths live under Application.persistentDataPath, which embeds the
            // Windows account name): never put a path in .Message, where a generic
            // catch-and-log path could pick it up without anyone choosing to.
            public readonly string DataDir;
            public readonly string PreRestorePath;

            public RollbackFailedException(string dataDir, string preRestorePath, Exception inner)
                : base("Restore rollback failed. See the DataDir/PreRestorePath properties and docs/backup_restore_howto.md.", inner)
            {
                DataDir = dataDir;
                PreRestorePath = preRestorePath;
            }
        }

        public static RecoveryOutcome ResumeIfNeeded(string appRootDir, string dataDir)
        {
            string markerPath = Path.Combine(appRootDir, "restore_state.json"); // allow-literal: SPEC 17.7 exact fixed marker file name
            var marker = RestoreMarker.ReadIfExists(markerPath);
            if (marker == null)
            {
                return new RecoveryOutcome { MarkerFound = false };
            }

            string preRestorePath = Path.Combine(appRootDir, marker.PreRestoreFolderName);

            switch (marker.Step)
            {
                case RestoreSteps.Started:
                    // Nothing was moved yet.
                    RestoreMarker.Delete(markerPath);
                    return new RecoveryOutcome { MarkerFound = true, RolledBack = false, Completed = false, Detail = "step 'started': nothing was moved; marker deleted" };

                case RestoreSteps.MovedAside:
                case RestoreSteps.Copied:
                case RestoreSteps.Rekeyed:
                    try
                    {
                        if (Directory.Exists(dataDir))
                        {
                            Directory.Delete(dataDir, true);
                        }
                        if (Directory.Exists(preRestorePath))
                        {
                            Directory.Move(preRestorePath, dataDir);
                        }
                    }
                    catch (Exception e)
                    {
                        throw new RollbackFailedException(dataDir, preRestorePath, e);
                    }
                    RestoreMarker.Delete(markerPath);
                    return new RecoveryOutcome { MarkerFound = true, RolledBack = true, Detail = $"rolled back from step '{marker.Step}'" };

                case RestoreSteps.Verified:
                    // The restore succeeded; delete the marker.
                    RestoreMarker.Delete(markerPath);
                    return new RecoveryOutcome { MarkerFound = true, Completed = true, Detail = "restore had already succeeded; marker cleared" };

                default:
                    throw new InvalidOperationException($"Unknown restore marker step '{marker.Step}'.");
            }
        }
    }
}
