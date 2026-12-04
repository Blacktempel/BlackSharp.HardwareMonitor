// SPDX-License-Identifier: MPL-2.0

using System.Diagnostics;

namespace BlackSharp.HardwareMonitor.Service.Startup
{
    /// <summary>
    /// Executes Linux session commands and captures their process output.
    /// </summary>
    internal class LinuxTraySessionCommandRunner
    {
        #region Internal

        /// <summary>
        /// Runs a login manager or desktop launcher utility.
        /// </summary>
        /// <param name="executable">The utility to run.</param>
        /// <param name="arguments">The utility arguments.</param>
        /// <returns>The exit code and captured output.</returns>
        internal virtual ProcessResult Run(string executable, params string[] arguments)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName               = executable,
                CreateNoWindow         = true,
                RedirectStandardOutput = true,
                RedirectStandardError  = true,
                UseShellExecute        = false,
            };

            // Add each argument to the utility's argument list.
            foreach (var argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using var process = Process.Start(startInfo);

            if (process == null)
            {
                return new ProcessResult(-1, string.Empty, "Process could not be started.");
            }

            using var timeoutSource = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            var outputTask = process.StandardOutput.ReadToEndAsync(timeoutSource.Token);
            var errorTask  = process.StandardError .ReadToEndAsync(timeoutSource.Token);

            try
            {
                process.WaitForExitAsync(timeoutSource.Token).GetAwaiter().GetResult();

                Task.WhenAll(outputTask, errorTask).GetAwaiter().GetResult();

                return new ProcessResult(process.ExitCode, outputTask.Result, errorTask.Result);
            }
            catch (OperationCanceledException)
            {
                process.Kill(true);

                return new ProcessResult(-1, string.Empty, "The session launcher timed out.");
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Contains the result of a session-registration utility.
        /// </summary>
        internal readonly struct ProcessResult
        {
            #region Constructor

            /// <summary>
            /// Initializes a utility process result.
            /// </summary>
            /// <param name="exitCode">The process exit code.</param>
            /// <param name="output">The captured standard output.</param>
            /// <param name="error">The captured standard error.</param>
            public ProcessResult(int exitCode, string output, string error)
            {
                ExitCode = exitCode;
                Output   = output;
                Error    = error;
            }

            #endregion

            #region Properties

            /// <summary>
            /// Gets the exit code.
            /// </summary>
            public int ExitCode { get; }

            /// <summary>
            /// Gets the captured standard output.
            /// </summary>
            public string Output { get; }

            /// <summary>
            /// Gets the captured standard error.
            /// </summary>
            public string Error { get; }

            #endregion
        }

        #endregion
    }
}
