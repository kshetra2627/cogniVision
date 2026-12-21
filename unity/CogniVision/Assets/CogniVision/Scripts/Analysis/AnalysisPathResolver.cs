using System.IO;

namespace CogniVision.Analysis
{
    /// <summary>SPEC.md section 2.4's `analysis.python_path`/`script_path` are documented
    /// (docs/DEMO_GUIDE.md) as relative to `Builds/Windows/` -- the real `.exe`'s own
    /// folder when double-clicked. BLOCKING BUG found 2026-12-20 (HUMAN_CHECKS): the real
    /// production path (`ProductionSessionController`) used to pass that relative string
    /// straight through to `Process.Start` with no `WorkingDirectory` set, so resolution
    /// silently depended on whatever directory the *parent* process (the Player itself)
    /// happened to have as its current directory at the moment -- not guaranteed to be the
    /// exe's own folder for every way a clinician might launch it (a shortcut with a
    /// different "Start in" folder, launching from a different working directory, etc.).
    /// `Application.dataPath` is the one thing Unity always sets correctly regardless of
    /// how the Player was launched (`&lt;exe folder&gt;/&lt;ProductName&gt;_Data`), so every
    /// analysis path is resolved from that instead, independent of the process's current
    /// directory.</summary>
    public static class AnalysisPathResolver
    {
        /// <summary>appDataPath is Application.dataPath (`.../CogniVision_Data`);
        /// relativeToAppRoot is the config's own python_path/script_path string, documented
        /// as relative to the app root (one level above CogniVision_Data, i.e. the folder
        /// containing the real .exe).</summary>
        public static string ResolveAbsolutePath(string appDataPath, string relativeToAppRoot)
        {
            string appRoot = Path.Combine(appDataPath, "..");
            return Path.GetFullPath(Path.Combine(appRoot, relativeToAppRoot));
        }
    }
}
