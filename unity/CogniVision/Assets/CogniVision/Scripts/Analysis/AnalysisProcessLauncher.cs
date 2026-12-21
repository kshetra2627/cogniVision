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
                // BLOCKING BUG found 2026-12-20 (HUMAN_CHECKS): defense in depth alongside
                // the caller now always resolving pythonPath/scriptPath to absolute paths
                // (AnalysisPathResolver) -- explicitly anchoring the child process's own
                // working directory to the script's folder means analyze.py's own behavior
                // never depends on whatever directory happened to launch this process.
                WorkingDirectory = System.IO.Path.GetDirectoryName(scriptPath),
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

            try
            {
                using var process = new Process { StartInfo = startInfo };
                process.OutputDataReceived += (_, e) => { if (e.Data != null) stdout.Append(e.Data).Append('\n'); };
                process.ErrorDataReceived += (_, e) => { if (e.Data != null) stderr.Append(e.Data).Append('\n'); };

                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                try
                {
                    // SPEC 2.4/17.6: the key is never put in a managed string; it is written
                    // to stdin from a char[] and the buffer is cleared immediately after.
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
            catch (Exception e)
            {
                // BLOCKING BUG found 2026-12-20 (HUMAN_CHECKS): a bad pythonPath/scriptPath
                // (e.g. still pointing nowhere real) used to throw straight out of
                // Process.Start, uncaught -- SessionAnalysisService.RunAndStore never got a
                // chance to mark report_status = "failed" at all, let alone gracefully.
                // SPEC 2.4's own "treats it as failure" intent is honored for every way
                // launching the analysis process can fail, not only a clean non-zero exit.
                Array.Clear(keyHexChars, 0, keyHexChars.Length);
                return new AnalysisProcessResult
                {
                    ExitCode = -1, // allow-literal: no real process ever ran to produce an exit code; -1 is never a valid Python exit code, so it never aliases a real one
                    Stdout = stdout.ToString(),
                    Stderr = e.Message, // allow-literal: already-fixed, generic exception message, not composed here
                    TimedOut = false,
                };
            }
        }
    }
}
