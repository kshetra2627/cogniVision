using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CogniVision.Editor
{
    /// <summary>SPEC.md section 22: Milestone A's final item, "Windows standalone build."
    /// Run via `-batchmode -quit -executeMethod CogniVision.Editor.WindowsBuildScript.BuildWindows64`.
    /// Output goes to `&lt;repo_root&gt;/Builds/Windows/CogniVision.exe` (gitignored,
    /// CLAUDE.md/PROGRESS.md's "gitignored Builds/" convention). Release configuration, not
    /// Development Build -- ReleaseBuildCleanlinessTests only proves the source compiles
    /// cleanly for release; this is what actually proves the built Player itself contains
    /// none of what that test checks for (no test DB key, no test-gated code compiled in,
    /// no fast-timing test config shipped).</summary>
    public static class WindowsBuildScript
    {
        [MenuItem("CogniVision/Build Windows (Release)")]
        public static void BuildWindows64()
        {
            // BLOCKING BUG found 2026-12-18: CogniVision's custom shaders were stripped from
            // every build (Shader.Find is the only reference anywhere, so the build pipeline
            // never knew they were needed), leaving the whole live session blank. Applied
            // here, every build, not just once by hand -- see AlwaysIncludedShadersSetup's
            // own doc comment for the full story.
            AlwaysIncludedShadersSetup.EnsureAlwaysIncludedShaders();

            string repoRoot = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "..", ".."));
            string outputDir = System.IO.Path.Combine(repoRoot, "Builds", "Windows");
            string outputExe = System.IO.Path.Combine(outputDir, "CogniVision.exe");

            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("WindowsBuildScript: no enabled scenes in EditorBuildSettings."); // allow-literal: Editor-only tooling diagnostic, never ships
                EditorApplication.Exit(1);
                return;
            }

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputExe,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None, // Release, not Development Build -- see class doc comment
            };

            var report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            Debug.Log($"WindowsBuildScript: result={summary.result} totalSize={summary.totalSize} totalErrors={summary.totalErrors} totalWarnings={summary.totalWarnings} outputPath={summary.outputPath}"); // allow-literal: Editor-only tooling diagnostic, never ships

            if (summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                EditorApplication.Exit(1);
            }
        }
    }
}
