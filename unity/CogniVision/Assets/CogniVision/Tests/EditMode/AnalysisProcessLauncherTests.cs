using NUnit.Framework;
using CogniVision.Analysis;

namespace CogniVision.Tests.EditMode
{
    /// <summary>HUMAN_CHECKS 2026-12-20: a bad pythonPath used to throw straight out of
    /// Process.Start, uncaught -- SessionAnalysisService.RunAndStore never got a chance to
    /// mark report_status = "failed" at all, let alone gracefully (SessionEngine.Complete()
    /// has no try/catch around the call). SPEC 2.4's own "treats it as failure" intent must
    /// hold for every way launching the analysis process can fail, not only a clean
    /// non-zero exit.</summary>
    public class AnalysisProcessLauncherTests
    {
        [Test]
        public void Run_PythonPathDoesNotExist_ReturnsGracefulFailure_DoesNotThrow()
        {
            var keyHexChars = "00112233445566778899aabbccddeeff00112233445566778899aabbccddee".ToCharArray();

            AnalysisProcessResult result = null;
            Assert.DoesNotThrow(() =>
            {
                result = AnalysisProcessLauncher.Run(
                    pythonPath: "C:/this/path/does/not/exist/python.exe",
                    scriptPath: "C:/this/path/does/not/exist/analyze.py",
                    sessionId: "test-session",
                    dbPath: "C:/this/path/does/not/exist/cognivision.db",
                    keyHexChars: keyHexChars,
                    timeoutSeconds: 5);
            });

            Assert.That(result, Is.Not.Null);
            Assert.That(result.ExitCode, Is.Not.EqualTo(0), "a failed launch must never report success");
            Assert.That(result.TimedOut, Is.False, "this is a launch failure, not a timeout");
        }
    }
}
