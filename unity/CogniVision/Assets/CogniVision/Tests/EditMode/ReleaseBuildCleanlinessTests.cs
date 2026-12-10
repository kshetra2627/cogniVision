using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md Step 13b: a release build must contain no test-gated code, no test
    /// DB key, and no fast-timing test config -- source/asset scans, not an actual
    /// BuildPipeline invocation (too slow for the suite; every other hardcoding/architecture
    /// rule in this project is enforced the same static-scan way, see
    /// tools/check_hardcoding.py).</summary>
    public class ReleaseBuildCleanlinessTests
    {
        private static string RepoRoot =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", ".."));

        private static string ScriptsRoot =>
            Path.Combine(RepoRoot, "unity", "CogniVision", "Assets", "CogniVision", "Scripts");

        private static string StreamingAssetsConfigDir =>
            Path.Combine(RepoRoot, "unity", "CogniVision", "Assets", "StreamingAssets", "CogniVision", "config");

        private const string TestDbKeyHex = "2d8f4a6c1e3b5907af2c4e6b8d0f2a4c6e8b0d2f4a6c8e0b2d4f6a8c0e2b4d6f"; // allow-literal: LiveSessionController's own disposable throwaway DB key, copied here only to assert it never appears in production code

        private string LiveSessionControllerSource =>
            File.ReadAllText(Path.Combine(ScriptsRoot, "Session", "LiveSessionController.cs"));

        [Test]
        public void LiveSessionController_IsEntirelyGatedBehindUnityIncludeTests()
        {
            string[] lines = LiveSessionControllerSource.Replace("\r\n", "\n").Split('\n');
            int ifIndex = System.Array.FindIndex(lines, l => l.TrimStart().StartsWith("#if UNITY_INCLUDE_TESTS"));
            int endifIndex = System.Array.FindLastIndex(lines, l => l.TrimStart().StartsWith("#endif"));

            Assert.That(ifIndex, Is.GreaterThan(-1), "LiveSessionController.cs must open an '#if UNITY_INCLUDE_TESTS' guard.");
            Assert.That(endifIndex, Is.GreaterThan(ifIndex), "The '#if UNITY_INCLUDE_TESTS' guard must close with a later '#endif'.");

            // Everything after the matching #endif must be nothing but trailing closing
            // braces/whitespace for the enclosing namespace -- no executable code can sit
            // outside the guard, or it would compile into a release build regardless.
            for (int i = endifIndex + 1; i < lines.Length; i++)
            {
                string trimmed = lines[i].Trim();
                Assert.That(trimmed == string.Empty || trimmed == "}", Is.True,
                    $"Line {i + 1} of LiveSessionController.cs (\"{trimmed}\") sits outside the UNITY_INCLUDE_TESTS guard.");
            }
        }

        [Test]
        public void TestDbKeyLiteral_AppearsOnlyInsideTheGatedLiveSessionController()
        {
            foreach (string path in Directory.EnumerateFiles(ScriptsRoot, "*.cs", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(path);
                if (!text.Contains(TestDbKeyHex)) continue;

                Assert.That(Path.GetFileName(path), Is.EqualTo("LiveSessionController.cs"),
                    $"The test DB key literal must not appear in production script {path}.");
            }
        }

        [Test]
        public void ProductionSessionController_IsNotTestGated_AndReferencesNoTestFixture()
        {
            string path = Path.Combine(ScriptsRoot, "Session", "ProductionSessionController.cs");
            string[] codeLines = File.ReadAllText(path).Replace("\r\n", "\n").Split('\n')
                .Where(l => !l.TrimStart().StartsWith("///")).ToArray();
            string code = string.Join("\n", codeLines);

            Assert.That(codeLines.Any(l => l.TrimStart().StartsWith("#if UNITY_INCLUDE_TESTS")), Is.False,
                "ProductionSessionController must compile into every build, including release (a mention inside a doc comment is fine; an actual #if directive is not).");
            Assert.That(code, Does.Not.Contain(TestDbKeyHex));
            Assert.That(code, Does.Not.Contain("_fast.json"),
                "ProductionSessionController must never reference a fast-timing test config by name outside a doc comment.");
        }

        [Test]
        public void StreamingAssetsConfig_ShipsNoFastTimingTestConfig()
        {
            var fastFiles = Directory.EnumerateFiles(StreamingAssetsConfigDir, "*_fast*.json", SearchOption.AllDirectories).ToList();

            Assert.That(fastFiles, Is.Empty,
                "StreamingAssets ships verbatim into every build (release included). Fast-timing test " +
                "configs must live under Tests/PlayMode/TestData/config/ instead, loaded only via " +
                "LiveSessionController.DebugConfigDirectoryOverride, which production code never sets. Found: " +
                string.Join(", ", fastFiles));
        }
    }
}
