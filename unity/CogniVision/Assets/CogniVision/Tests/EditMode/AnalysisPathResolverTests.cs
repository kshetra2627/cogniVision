using System;
using System.IO;
using NUnit.Framework;
using CogniVision.Analysis;

namespace CogniVision.Tests.EditMode
{
    /// <summary>HUMAN_CHECKS 2026-12-20: "every session says Report: Failed in the built
    /// app." Root cause: ProductionSessionController used to pass analysis.python_path/
    /// script_path (documented as relative to Builds/Windows/) straight through to
    /// Process.Start with no WorkingDirectory set, so resolution silently depended on
    /// whatever directory the Player process happened to have as its current directory --
    /// never guaranteed to be the exe's own folder. These tests prove the fix
    /// (AnalysisPathResolver, anchored at Application.dataPath) is genuinely independent of
    /// the process's current directory, by changing it mid-test and confirming the result
    /// never changes.</summary>
    public class AnalysisPathResolverTests
    {
        private string _originalCurrentDirectory;

        [SetUp]
        public void SetUp()
        {
            _originalCurrentDirectory = Environment.CurrentDirectory;
        }

        [TearDown]
        public void TearDown()
        {
            Environment.CurrentDirectory = _originalCurrentDirectory;
        }

        [Test]
        public void ResolveAbsolutePath_IndependentOfProcessCurrentDirectory()
        {
            // "C:\\" explicitly, not "C:" -- Path.Combine("C:", ...) builds a drive-relative
            // path (no leading backslash), which .NET itself resolves against the current
            // directory of that drive, accidentally reproducing the exact cwd-dependence
            // this test exists to rule out, in the test's own fixture rather than the code
            // under test.
            string fakeAppDataPath = Path.Combine("C:\\", "FakeBuilds", "Windows", "CogniVision_Data");
            string relative = "../../analysis/.venv/Scripts/python.exe";

            Environment.CurrentDirectory = Path.GetTempPath();
            string resolvedFromTemp = AnalysisPathResolver.ResolveAbsolutePath(fakeAppDataPath, relative);

            Environment.CurrentDirectory = Path.GetFullPath(Path.Combine(Path.GetTempPath(), ".."));
            string resolvedFromParent = AnalysisPathResolver.ResolveAbsolutePath(fakeAppDataPath, relative);

            Assert.That(resolvedFromTemp, Is.EqualTo(resolvedFromParent),
                "the resolved path must never depend on the process's current directory");
            // fakeAppDataPath is C:\FakeBuilds\Windows\CogniVision_Data -- "FakeBuilds" and
            // "Windows" stand in for the real Builds\Windows pair, so "C:\" itself is the
            // repo-root equivalent: appDataPath/.. = C:\FakeBuilds\Windows, then the
            // config's own "../../" goes up two more (to C:\FakeBuilds, then C:\).
            Assert.That(resolvedFromTemp, Is.EqualTo(Path.GetFullPath(Path.Combine("C:\\", "analysis", ".venv", "Scripts", "python.exe"))),
                "two levels up from CogniVision_Data's own parent (to the repo/app root) then the config's own relative path");
        }

        [Test]
        public void ResolveAbsolutePath_MatchesRealRepoLayout_PythonExeActuallyExists()
        {
            // The real Application.dataPath in the Unity Editor is .../unity/CogniVision/Assets
            // -- exactly two directory levels below the repo root, the same depth
            // Builds/Windows/CogniVision_Data sits below it in a real build, which is why
            // the same "up two, then the config's own relative path" formula resolves
            // correctly in both contexts.
            string editorAppDataPath = UnityEngine.Application.dataPath;
            string resolved = AnalysisPathResolver.ResolveAbsolutePath(editorAppDataPath, "../../analysis/.venv/Scripts/python.exe");

            Assert.That(File.Exists(resolved), Is.True, $"expected the real venv python at {resolved}");
        }
    }
}
