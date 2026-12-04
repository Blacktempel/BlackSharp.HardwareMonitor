// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.HardwareMonitor.UI.Services;
using BlackSharp.Platform.Startup.Models;
using System.Diagnostics;
using System.Runtime.InteropServices;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Tests.Services
{
    /// <summary>
    /// Verifies desktop tray registration and launch decisions with recorded platform operations.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorTrayStartupServiceTests
    {
        #region Public

        /// <summary>
        /// Checks that the tray creates the current user's login entry using the installed apphost.
        /// An already running tray prevents an immediate launch.
        /// </summary>
        /// <param name="isWindows">Whether to exercise the Windows registration path.</param>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void AppliesLoginPolicyIndependentlyFromImmediateLaunch(bool isWindows)
        {
            // Arrange
            using var desktop = new RecordedDesktop(isWindows ? OSPlatform.Windows : OSPlatform.Linux);
            var startup       = new HardwareMonitorTrayStartupService(desktop);
            var executable    = desktop.GetAppHostPath(isWindows);
            File.WriteAllText(executable, "Apphost fixture");
            File.WriteAllText(desktop.AssemblyPath, "Managed tray fixture");
            desktop.TrayRunning = true;

            // Act
            startup.Apply(true, true);

            // Assert
            Assert.IsTrue(desktop.RegistrationEnabled);
            Assert.AreEqual(executable, desktop.RegistrationCommand.ExecutablePath);
            Assert.IsEmpty(desktop.RegistrationCommand.Arguments);
            Assert.AreEqual(desktop.ApplicationDirectory, desktop.RegistrationCommand.WorkingDirectory);
            Assert.HasCount(1, desktop.RegistrationTargets);
            Assert.AreEqual(
                isWindows
                    ? "BlackSharp Service Tray S-1-5-21-1024"
                    : Path.Combine(desktop.ApplicationDirectory, "autostart", "blacksharp-service-tray.desktop"),
                desktop.RegistrationTargets[0]);
            Assert.AreEqual(
                isWindows ? LanguageResources.StartTrayAtLoginToolTip : "BlackSharp Service",
                desktop.RegistrationLabel);
            Assert.IsEmpty(desktop.Launches);
            Assert.AreEqual(1, desktop.LeaseChecks);

            // Act
            desktop.TrayRunning = false;
            startup.Apply(true, false);

            // Assert
            Assert.IsFalse(desktop.RegistrationEnabled);
            Assert.IsNull(desktop.RegistrationCommand);
            Assert.HasCount(2, desktop.RegistrationTargets);
            Assert.AreEqual(desktop.RegistrationTargets[0], desktop.RegistrationTargets[1]);
            var launch = desktop.Launches.Single();
            Assert.AreEqual(executable, launch.FileName);
            Assert.AreEqual(isWindows, launch.UseShellExecute);
            Assert.IsEmpty(launch.ArgumentList);
            Assert.AreEqual(string.Empty, launch.Arguments);
            Assert.AreEqual(2, desktop.LeaseChecks);

            // Act
            startup.Apply(false, true);

            // Assert
            Assert.IsFalse(desktop.RegistrationEnabled);
            Assert.IsNull(desktop.RegistrationCommand);
            Assert.HasCount(3, desktop.RegistrationTargets);
            Assert.AreEqual(desktop.RegistrationTargets[0], desktop.RegistrationTargets[2]);
            Assert.HasCount(1, desktop.Launches);
            Assert.AreEqual(2, desktop.LeaseChecks);
        }

        /// <summary>
        /// Verifies the managed fallback preserves a path containing spaces as one process argument.
        /// </summary>
        /// <param name="isWindows">Whether to test the Windows shell argument representation.</param>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void ManagedTrayUsesTheCorrectArgumentForThePlatform(bool isWindows)
        {
            // Arrange
            using var desktop = new RecordedDesktop(isWindows ? OSPlatform.Windows : OSPlatform.Linux);
            var startup       = new HardwareMonitorTrayStartupService(desktop);
            File.WriteAllText(desktop.AssemblyPath, "Managed tray fixture");

            // Act
            startup.Apply(true, true);

            // Assert
            Assert.IsTrue(desktop.RegistrationEnabled);
            Assert.AreEqual("dotnet", desktop.RegistrationCommand.ExecutablePath);
            Assert.AreEqual(desktop.AssemblyPath, desktop.RegistrationCommand.Arguments.Single());
            var launch = desktop.Launches.Single();
            Assert.AreEqual("dotnet", launch.FileName);
            Assert.AreEqual(desktop.ApplicationDirectory, launch.WorkingDirectory);
            Assert.AreEqual(ProcessWindowStyle.Hidden, launch.WindowStyle);
            Assert.AreEqual(isWindows, launch.UseShellExecute);

            if (isWindows)
            {
                Assert.AreEqual("\"" + desktop.AssemblyPath + "\"", launch.Arguments);
                Assert.IsEmpty(launch.ArgumentList);
            }
            else
            {
                Assert.AreEqual(string.Empty, launch.Arguments);
                Assert.AreEqual(desktop.AssemblyPath, launch.ArgumentList.Single());
            }
        }

        /// <summary>
        /// Verifies that startup registration can be removed when the executable is missing. Enabling it reports the missing executable.
        /// </summary>
        [TestMethod]
        public void CanRemoveRegistrationWhenTrayExecutableIsMissing()
        {
            // Arrange
            using var desktop = new RecordedDesktop(OSPlatform.Linux);
            var startup       = new HardwareMonitorTrayStartupService(desktop);

            // Act
            startup.Apply(false, false);
            var failure = Assert.ThrowsExactly<FileNotFoundException>(() => startup.Apply(true, true));

            // Assert
            Assert.AreEqual(desktop.GetAppHostPath(false), failure.FileName);
            Assert.IsFalse(desktop.RegistrationEnabled);
            Assert.HasCount(1, desktop.RegistrationTargets);
            Assert.IsEmpty(desktop.Launches);
            Assert.AreEqual(0, desktop.LeaseChecks);
        }

        /// <summary>
        /// Verifies that a Windows login task isn't changed when the signed-in user's SID is unavailable.
        /// </summary>
        [TestMethod]
        public void MissingWindowsUserSidPreventsRegistration()
        {
            // Arrange
            using var desktop = new RecordedDesktop(OSPlatform.Windows) { WindowsUserSID = null };
            var startup       = new HardwareMonitorTrayStartupService(desktop);

            // Act
            Assert.ThrowsExactly<InvalidOperationException>(() => startup.Apply(false, false));

            // Assert
            Assert.IsEmpty(desktop.RegistrationTargets);
            Assert.IsEmpty(desktop.Launches);
        }

        /// <summary>
        /// Verifies that platforms with no registration adapter can report an unsuccessful immediate launch.
        /// </summary>
        [TestMethod]
        public void OtherPlatformDoesNotRegisterAndReportsLaunchFailure()
        {
            // Arrange
            using var desktop = new RecordedDesktop(OSPlatform.OSX) { StartSucceeds = false };
            var startup       = new HardwareMonitorTrayStartupService(desktop);
            File.WriteAllText(desktop.GetAppHostPath(false), "Apphost fixture");

            // Act
            Assert.ThrowsExactly<InvalidOperationException>(() => startup.Apply(true, true));

            // Assert
            Assert.IsEmpty(desktop.RegistrationTargets);
            Assert.AreEqual(desktop.GetAppHostPath(false), desktop.Launches.Single().FileName);
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Records simulated startup registrations and launch requests.
        /// </summary>
        private sealed class RecordedDesktop : HardwareMonitorTrayStartupService.ITrayStartupRuntime, IDisposable
        {
            #region Constructor

            /// <summary>
            /// Creates a temporary directory for tray installation fixtures.
            /// </summary>
            /// <param name="platform">The simulated desktop platform.</param>
            public RecordedDesktop(OSPlatform platform)
            {
                Platform             = platform;
                ApplicationDirectory = Directory.CreateTempSubdirectory("tray startup ").FullName;
            }

            #endregion

            #region Properties

            /// <inheritdoc/>
            public OSPlatform Platform { get; }

            /// <inheritdoc/>
            public string ApplicationDirectory { get; }

            /// <summary>
            /// Gets the path to a managed tray fixture.
            /// </summary>
            public string AssemblyPath => Path.Combine(ApplicationDirectory, HardwareMonitorUpdateDefaults.TrayAssemblyName);

            /// <summary>
            /// Gets or sets the simulated Windows SID.
            /// </summary>
            public string WindowsUserSID { get; init; } = "S-1-5-21-1024";

            /// <summary>
            /// Gets or sets whether another tray instance is present.
            /// </summary>
            public bool TrayRunning { get; set; }

            /// <summary>
            /// Gets or initializes the result of a tray launch.
            /// </summary>
            public bool StartSucceeds { get; init; } = true;

            /// <summary>
            /// Gets the number of tray lease queries.
            /// </summary>
            public int LeaseChecks { get; private set; }

            /// <summary>
            /// Gets the task names or desktop entry paths recorded in invocation order.
            /// </summary>
            public List<string> RegistrationTargets { get; } = new();

            /// <summary>
            /// Gets the label of the latest registration.
            /// </summary>
            public string RegistrationLabel { get; private set; }

            /// <summary>
            /// Gets the latest requested login startup state.
            /// </summary>
            public bool RegistrationEnabled { get; private set; }

            /// <summary>
            /// Gets the latest registration command, or <see langword="null"/> for removal.
            /// </summary>
            public StartupCommand RegistrationCommand { get; private set; }

            /// <summary>
            /// Gets the immediate launch descriptions recorded in invocation order.
            /// </summary>
            public List<ProcessStartInfo> Launches { get; } = new();

            #endregion

            #region Public

            /// <summary>
            /// Gets the path to the configured platform's apphost fixture.
            /// </summary>
            /// <param name="isWindows">Whether the executable requires a Windows extension.</param>
            /// <returns>The apphost fixture path.</returns>
            public string GetAppHostPath(bool isWindows)
            {
                return Path.Combine(ApplicationDirectory, HardwareMonitorUpdateDefaults.TrayExecutableBaseName + (isWindows ? ".exe" : string.Empty));
            }

            /// <inheritdoc/>
            public string GetCurrentWindowsUserSID()
            {
                return WindowsUserSID;
            }

            /// <inheritdoc/>
            public string GetLinuxAutostartDirectory()
            {
                return Path.Combine(ApplicationDirectory, "autostart");
            }

            /// <inheritdoc/>
            public void SetWindowsLoginTask(string name, string description, StartupCommand command, bool enabled)
            {
                RecordRegistration(name, description, command, enabled);
            }

            /// <inheritdoc/>
            public void SetLinuxDesktopEntry(string path, string name, StartupCommand command, bool enabled)
            {
                RecordRegistration(path, name, command, enabled);
            }

            /// <inheritdoc/>
            public bool IsTrayRunning()
            {
                LeaseChecks++;

                return TrayRunning;
            }

            /// <inheritdoc/>
            public bool StartTray(ProcessStartInfo startInfo)
            {
                Launches.Add(startInfo);

                return StartSucceeds;
            }

            /// <summary>
            /// Deletes the temporary directory and its tray fixtures.
            /// </summary>
            public void Dispose()
            {
                Directory.Delete(ApplicationDirectory, true);
            }

            #endregion

            #region Private

            /// <summary>
            /// Records the named task or autostart entry and its requested state.
            /// </summary>
            /// <param name="target">The task name or desktop entry path.</param>
            /// <param name="label">The localized task description or tray display name.</param>
            /// <param name="command">The requested command, or <see langword="null"/> for removal.</param>
            /// <param name="enabled">Whether login startup is enabled.</param>
            private void RecordRegistration(string target, string label, StartupCommand command, bool enabled)
            {
                RegistrationTargets.Add(target);
                RegistrationLabel   = label;
                RegistrationCommand = command;
                RegistrationEnabled = enabled;
            }

            #endregion
        }

        #endregion
    }
}
