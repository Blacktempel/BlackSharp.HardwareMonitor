// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.HardwareMonitor.UI.Services;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.CommandLine;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Releases;
using System.Net;

namespace BlackSharp.HardwareMonitor.UI.Tests.Services
{
    /// <summary>
    /// Verifies application update checks and process command planning using private fixtures.
    /// </summary>
    [TestClass]
    public sealed class AvaloniaApplicationLifecycleTests
    {
        #region Public

        /// <summary>
        /// Verifies that an update check exposes the release notes but does not start the updater.
        /// </summary>
        /// <param name="olderInstallation">Whether the installed version precedes the release.</param>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task UpdateCheckShowsNotesOnlyForAnAvailableRelease(bool olderInstallation)
        {
            // Arrange
            var released       = new Version(2, 0, 0);
            var installed      = olderInstallation ? new Version(1, 0, 0) : released;
            using var http     = new HttpClient(new ReleaseFixture());
            using var releases = new GitHubReleaseClient("fixture", "mosaic", http);

            var service = new AvaloniaApplicationUpdateService(releases, installed);

            // Act
            var update = await service.CheckForUpdateAsync(CancellationToken.None);

            // Assert
            Assert.IsFalse(update.UpdateStarted);
            Assert.AreEqual(olderInstallation, update.IsUpdateAvailable);
            Assert.AreEqual(released, update.AvailableVersion);
            Assert.AreEqual(olderInstallation, update.HasReleaseNotes);

            if (olderInstallation)
            {
                Assert.AreEqual("## Fixture release notes", update.ReleaseNotes);
            }
        }

        /// <summary>
        /// Verifies native and framework-dependent update commands, including paths containing spaces.
        /// </summary>
        /// <param name="native">Whether the deployment includes a native updater launcher.</param>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void UpdaterCommandSelectsTheInstalledLauncherAndPassesIndividualArguments(bool native)
        {
            // Arrange
            var parent = Directory.CreateTempSubdirectory("mosaic-updater-plan-");

            try
            {
                var directory = parent.CreateSubdirectory("Managed Install").FullName;
                var executable = Path.Combine(directory,
                    native ? HardwareMonitorUpdateDefaults.UpdaterExecutableName : HardwareMonitorUpdateDefaults.UpdaterAssemblyName);
                var application = Path.Combine(directory, native ? "Custom Mosaic Launcher" : HardwareMonitorUpdateDefaults.ApplicationAssemblyName);

                File.WriteAllText(executable, "fixture");
                File.WriteAllText(application, "fixture");

                var processPath = native ? application : Path.Combine(parent.FullName, "dotnet");

                // Act
                var plan = AvaloniaApplicationUpdateService.BuildUpdaterStartInfo(directory, processPath, 23451, "de-DE");

                // Assert
                Assert.AreEqual(native ? executable : "dotnet", plan.FileName);
                Assert.AreEqual(directory, plan.WorkingDirectory);
                Assert.IsTrue(plan.UseShellExecute);

                var arguments = new List<string>();

                if (!native)
                {
                    arguments.Add(executable);
                }

                arguments.Add($"{UpdateCommandLine.CallingApplicationArg}={application}");
                arguments.Add($"{UpdateCommandLine.CallingProcessIDArg}=23451");
                arguments.Add($"{UpdateCommandLine.LanguageArg}=de-DE");
                arguments.Add(UpdateCommandLine.StartUpdateArg);

                CollectionAssert.AreEqual(arguments, plan.ArgumentList.ToArray());
            }
            finally
            {
                parent.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that restart retains the original paths and adds reset data only for a full reset.
        /// </summary>
        /// <param name="reset">Whether to request a full reset.</param>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void ReplacementCommandKeepsOriginalArgumentsAndConditionallyAddsTheResetMarker(bool reset)
        {
            // Arrange
            var directory  = Path.Combine(Path.GetTempPath(), "Example App");
            var executable = Path.Combine(directory, "MOSAIC");
            var report     = Path.Combine(directory, "report file.json");

            // Act
            var command = AvaloniaApplicationRestartService.BuildReplacementStartInfo(
                executable, directory, 23451, [executable, "--hardware-data", report], reset);

            // Assert
            Assert.AreEqual(executable, command.FileName);
            Assert.AreEqual(directory, command.WorkingDirectory);
            Assert.IsTrue(command.UseShellExecute);
            CollectionAssert.AreEqual(reset
                ? new[] { HardwareMonitorFullReset.ResetParentProcessArgument, "23451", "--hardware-data", report }
                : new[] { "--hardware-data", report },
                command.ArgumentList.ToArray());
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Returns the latest release metadata from memory.
        /// </summary>
        private sealed class ReleaseFixture : HttpMessageHandler
        {
            #region Protected

            /// <inheritdoc/>
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Assert.AreEqual("/repos/fixture/mosaic/releases/latest", request.RequestUri.AbsolutePath);

                var body = $$"""
                    {"tag_name":"2.0.0","body":"## Fixture release notes","assets":[
                        {"name":"{{HardwareMonitorUpdateDefaults.ProductToken}}.zip","browser_download_url":"https://fixture.invalid/archive"}
                    ]}
                    """;

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
            }

            #endregion
        }

        #endregion
    }
}
