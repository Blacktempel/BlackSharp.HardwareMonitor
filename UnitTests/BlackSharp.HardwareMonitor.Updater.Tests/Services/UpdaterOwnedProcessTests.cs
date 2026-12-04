// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Updater.Services;
using System.Diagnostics;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.Updater.Tests.Services
{
    /// <summary>
    /// Verifies process operations using shell fixtures created and owned by the tests.
    /// </summary>
    [TestClass]
    public sealed class UpdaterOwnedProcessTests
    {
        #region Public

        /// <summary>
        /// Checks that stopping by ID leaves a process outside the installation running.
        /// A subsequent explicit stop can safely be repeated.
        /// </summary>
        [TestMethod]
        public async Task StopRespectsTheInstallationBoundaryAndAcceptsAnExitedProcess()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();

            try
            {
                using var fixture = StartFixture(true);

                try
                {
                    // Act
                    await UpdaterProcessManager.StopProcessByIDAsync(fixture.Id, root.FullName);

                    // Assert
                    Assert.IsFalse(fixture.HasExited);

                    // Act
                    await UpdaterProcessManager.StopProcessAsync(fixture).WaitAsync(TimeSpan.FromSeconds(10));
                    await UpdaterProcessManager.StopProcessAsync(fixture);

                    // Assert
                    Assert.IsTrue(fixture.HasExited);
                }
                finally
                {
                    await CloseFixtureAsync(fixture);
                }
            }
            finally
            {
                root.Delete(true);
            }
        }

        /// <summary>
        /// Checks that restart validation reports the exit code of a process that has already stopped.
        /// </summary>
        [TestMethod]
        public async Task RestartValidationReportsAnExitedProcess()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();

            try
            {
                using var fixture = StartFixture(false);

                try
                {
                    var processID = fixture.Id;
                    await fixture.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
                    await UpdaterProcessManager.StopProcessByIDAsync(processID, root.FullName);

                    // Act and assert
                    var error = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
                        UpdaterProcessManager.VerifyRestartAsync(fixture, TimeSpan.FromSeconds(2)));

                    // Assert
                    Assert.AreEqual(23, fixture.ExitCode);
                    StringAssert.Contains(error.Message, "code 23");
                }
                finally
                {
                    await CloseFixtureAsync(fixture);
                }
            }
            finally
            {
                root.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that the batch stop applies its installation boundary to a supplied child handle.
        /// </summary>
        [TestMethod]
        public async Task BatchStopUsesOnlyCandidatesFromTheRequestedDirectory()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();

            try
            {
                using var fixture = StartFixture(true);
                try
                {
                    var ready = await fixture.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10));
                    Assert.AreEqual("READY", ready);
                    Assert.IsNotNull(fixture.MainModule);
                    var executableDirectory = Path.GetDirectoryName(fixture.MainModule.FileName);

                    // Act
                    await UpdaterProcessManager.StopMatchingProcessesAsync([Process.GetProcessById(fixture.Id)], root.FullName);

                    // Assert
                    Assert.IsFalse(fixture.HasExited);

                    // Act
                    await UpdaterProcessManager.StopMatchingProcessesAsync([Process.GetProcessById(fixture.Id)], executableDirectory)
                        .WaitAsync(TimeSpan.FromSeconds(10));

                    // Assert
                    Assert.IsTrue(fixture.HasExited);
                }
                finally
                {
                    await CloseFixtureAsync(fixture);
                }
            }
            finally
            {
                root.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that restart validation accepts an owned process that remains alive.
        /// </summary>
        [TestMethod]
        public async Task RestartValidationAcceptsAProcessThatStaysAlive()
        {
            // Arrange
            using var fixture = StartFixture(true);

            try
            {
                // Act
                await UpdaterProcessManager.VerifyRestartAsync(fixture, TimeSpan.Zero);

                // Assert
                Assert.IsFalse(fixture.HasExited);
            }
            finally
            {
                await CloseFixtureAsync(fixture);
            }
        }

        /// <summary>
        /// Verifies that launching a copied executable returns an owned process handle with the expected exit code.
        /// </summary>
        [TestMethod]
        public async Task TemporaryLaunchReturnsTheOwnedFixtureProcess()
        {
            // Arrange
            var root = Directory.CreateTempSubdirectory();

            try
            {
                bool windows = PlatformOperatingSystem.IsWindows();
                var command  = CreateFixtureCommand(false);
                var copy     = Path.Combine(root.FullName, windows ? "Fixture.exe" : "fixture");
                var original = File.ResolveLinkTarget(command.FileName, true)?.FullName ?? command.FileName;

                File.Copy(original, copy);
                Assert.IsFalse((File.GetAttributes(copy) & FileAttributes.ReparsePoint) != 0);

                if (!windows)
                {
                    File.SetUnixFileMode(copy, UnixFileMode.UserRead | UnixFileMode.UserExecute);
                }

                // Act
                using var fixture = UpdaterSelfCopy.StartTemporaryCopy(copy, command.ArgumentList);
                Assert.IsNotNull(fixture);

                await fixture.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));

                // Assert
                Assert.AreEqual(23, fixture.ExitCode);
            }
            finally
            {
                root.Delete(true);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Starts a shell with a fixed command that waits on its redirected input or exits with a known status.
        /// </summary>
        /// <param name="waitForInput">Whether to wait for the redirected input stream.</param>
        /// <returns>The owned child process.</returns>
        private static Process StartFixture(bool waitForInput)
        {
            return Process.Start(CreateFixtureCommand(waitForInput))
                ?? throw new InvalidOperationException("The fixture process could not be started.");
        }

        /// <summary>
        /// Builds the shell command for a process fixture with redirected input.
        /// </summary>
        /// <param name="waitForInput">Whether the shell should wait for input.</param>
        /// <returns>The fixed process execution settings.</returns>
        private static ProcessStartInfo CreateFixtureCommand(bool waitForInput)
        {
            bool windows = PlatformOperatingSystem.IsWindows();
            var start = new ProcessStartInfo
            {
                FileName               = windows ? Path.Combine(Environment.SystemDirectory, "cmd.exe") : "/bin/sh",
                CreateNoWindow         = true,
                UseShellExecute        = false,
                RedirectStandardInput  = true,
                RedirectStandardOutput = true,
            };

            if (windows)
            {
                start.ArgumentList.Add("/D");
                start.ArgumentList.Add("/Q");
                start.ArgumentList.Add("/C");
                start.ArgumentList.Add(waitForInput ? "echo READY& set /p fixtureInput=" : "exit /b 23");
            }
            else
            {
                start.ArgumentList.Add("-c");
                start.ArgumentList.Add(waitForInput ? "printf 'READY\\n'; read -r fixtureInput" : "exit 23");
            }

            return start;
        }

        /// <summary>
        /// Closes the owned fixture's redirected input and waits for it to exit.
        /// </summary>
        /// <param name="fixture">The child process created by the test.</param>
        /// <returns>A task that completes when the fixture exits.</returns>
        private static async Task CloseFixtureAsync(Process fixture)
        {
            fixture.StandardInput.Close();

            await fixture.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
        }

        #endregion
    }
}
