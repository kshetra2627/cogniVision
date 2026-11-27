using System;
using System.Diagnostics;
using System.Text;
using CogniVision.Core.Constants;

namespace CogniVision.Analysis
{
    public sealed class AnalysisProcessResult
    {
        public int ExitCode;
        public string Stdout;
        public string Stderr;
        public bool TimedOut;
    }

    /// <summary>SPEC.md section 2.4: "At Session Complete, Unity launches: python analyze.py
    /// --session &lt;session_id&gt; --db &lt;path_to_db&gt; --key-stdin". The key is written to
    /// stdin only -- never command-line arguments, environment variables, or files -- and
    /// the process is killed after analysis.timeout_s (section 2.4: "Unity kills the process
    /// after analysis.timeout_s and treats it as failure").</summary>
    public static class AnalysisProcessLauncher
    {
        public static AnalysisProcessResult Run(
            string pythonPath, string scriptPath, string sessionId, string dbPath, char[] keyHexChars, int timeoutSeconds)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = pythonPath,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            startInfo.ArgumentList.Add(scriptPath);
            startInfo.ArgumentList.Add("--session");
            startInfo.ArgumentList.Add(sessionId);
            startInfo.ArgumentList.Add("--db");
            startInfo.ArgumentList.Add(dbPath);
            startInfo.ArgumentList.Add("--key-stdin");

            var stdout = new StringBuilder();
            var stderr = new StringBuilder();

            using var process = new Process { StartInfo = startInfo };
            process.OutputDataReceived += (_, e) => { if (e.Data != null) stdout.Append(e.Data).Append('\n'); };
            process.ErrorDataReceived += (_, e) => { if (e.Data != null) stderr.Append(e.Data).Append('\n'); };

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            try
            {
                // SPEC 2.4/17.6: the key is never put in a managed string; it is written to
                // stdin from a char[] and the buffer is cleared immediately after.
                process.StandardInput.Write(keyHexChars);
                process.StandardInput.Write('\n');
                process.StandardInput.Close();
            }
            finally
            {
                Array.Clear(keyHexChars, 0, keyHexChars.Length);
            }

            bool exited = process.WaitForExit(timeoutSeconds * UnitConstants.MillisecondsPerSecond);
            if (!exited)
            {
                // Process.Kill(bool entireProcessTree) is not available under Unity's
                // scripting runtime; analyze.py does not itself spawn child processes, so
                // killing the single process is sufficient.
                try { process.Kill(); } catch { /* best effort */ }
                process.WaitForExit();
            }

            return new AnalysisProcessResult
            {
                ExitCode = process.ExitCode,
                Stdout = stdout.ToString(),
                Stderr = stderr.ToString(),
                TimedOut = !exited,
            };
        }
    }
}
