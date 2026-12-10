using System;
using System.IO;
using NUnit.Framework;
using CogniVision.Core.Logging;

namespace CogniVision.Tests.EditMode
{
    /// <summary>SPEC.md section 17.6: "Logs via a CvLog wrapper accepting only message-
    /// catalog ids + non-identifying parameters... Release builds log warnings and errors
    /// only." `LogMessageId`/`LogParamKey` are closed enums (CvLog.cs), so the "no free-form
    /// string, no patient code/username/key/password as a parameter" half of this rule is
    /// enforced by the compiler, not testable at runtime by definition -- there is no
    /// overload this test (or any other caller) could call with a raw string even if it
    /// wanted to. These tests cover the half that IS a runtime behavior: level filtering,
    /// release-build gating, and that a real log line actually lands on disk.</summary>
    public class CvLogTests
    {
        private static string TestLogDir =>
            Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", "..", "testdata", "cvlog", Guid.NewGuid().ToString("N")));

        [Test]
        public void Info_WritesALineContainingTheMessageIdAndParameters()
        {
            string dir = TestLogDir;
            CvLog.Configure(dir, "debug", isReleaseBuild: false);

            CvLog.Info(LogMessageId.SessionStarted, (LogParamKey.SessionId, "abc-123"), (LogParamKey.Mode, "assessment"));

            string logPath = Path.Combine(dir, "app.log");
            Assert.That(File.Exists(logPath), Is.True);
            string content = File.ReadAllText(logPath);
            Assert.That(content, Does.Contain("SessionStarted"));
            Assert.That(content, Does.Contain("SessionId=abc-123"));
            Assert.That(content, Does.Contain("Mode=assessment"));
        }

        [Test]
        public void ConfiguredLevel_FiltersOutLowerSeverityLines()
        {
            string dir = TestLogDir;
            CvLog.Configure(dir, "warn", isReleaseBuild: false);

            CvLog.Info(LogMessageId.SessionStarted, (LogParamKey.SessionId, "info-should-be-filtered"));
            CvLog.Warn(LogMessageId.ConfigIntegrityFailure, (LogParamKey.ErrorCode, "mismatch"));

            string content = File.ReadAllText(Path.Combine(dir, "app.log"));
            Assert.That(content, Does.Not.Contain("info-should-be-filtered"));
            Assert.That(content, Does.Contain("ConfigIntegrityFailure"));
        }

        [Test]
        public void ReleaseBuild_NeverLogsDebugOrInfoRegardlessOfConfiguredLevel()
        {
            string dir = TestLogDir;
            CvLog.Configure(dir, "debug", isReleaseBuild: true);

            CvLog.Debug(LogMessageId.SessionStarted, (LogParamKey.SessionId, "debug-should-be-suppressed"));
            CvLog.Info(LogMessageId.SessionCompleted, (LogParamKey.SessionId, "info-should-be-suppressed"));
            CvLog.Error(LogMessageId.UnhandledError, (LogParamKey.ErrorCode, "boom"));

            string logPath = Path.Combine(dir, "app.log");
            string content = File.Exists(logPath) ? File.ReadAllText(logPath) : string.Empty;
            Assert.That(content, Does.Not.Contain("debug-should-be-suppressed"));
            Assert.That(content, Does.Not.Contain("info-should-be-suppressed"));
            Assert.That(content, Does.Contain("UnhandledError"));
        }
    }
}
