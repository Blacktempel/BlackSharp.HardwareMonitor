// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Service.Startup;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Service.Hosting;
using BlackSharp.Platform.Startup.Models;
using System.Diagnostics;

namespace BlackSharp.HardwareMonitor.Service.Tests
{
    /// <summary>
    /// Verifies startup-policy failure handling using in-memory registration and persistence.
    /// </summary>
    [TestClass]
    public sealed class PrivilegedStartupSecurityTests
    {
        #region Public

        /// <summary>
        /// Verifies that a rejected saved startup command is removed and its disabled preference is persisted.
        /// </summary>
        [TestMethod]
        public void RejectedStartupIsRemovedAndPersistedAsDisabled()
        {
            // Arrange
            var options = new HardwareMonitorServiceOptions
            {
                StartWithOperatingSystem = true,
                ConfigurationPath        = "service.json",
            };

            var registration = new RejectingRegistration();
            var persistence  = new RecordedPersistence();

            // Act
            var rejection = HardwareMonitorStartupPolicy.Apply(registration, options, persistence);

            // Assert
            CollectionAssert.AreEqual(new[]
            {
                true,
                false,
            }, registration.Requests);

            Assert.IsFalse(options.StartWithOperatingSystem);

            Assert.AreEqual(false, persistence.SavedEnabled);

            Assert.IsNotNull(rejection);
        }

        /// <summary>
        /// Verifies that removal failure propagates after clearing and persisting the saved startup preference.
        /// </summary>
        [TestMethod]
        public void FailedRemovalStillClearsSavedStartupAndReportsTheFailure()
        {
            // Arrange
            var options = new HardwareMonitorServiceOptions
            {
                StartWithOperatingSystem = true,
                ConfigurationPath        = "service.json",
            };

            var registration = new RejectingRegistration
            {
                FailRemoval = true,
            };

            var persistence = new RecordedPersistence();

            // Act and assert
            Assert.ThrowsExactly<IOException>(() => HardwareMonitorStartupPolicy.Apply(
                registration,
                options,
                persistence));

            // Assert
            Assert.IsFalse(options.StartWithOperatingSystem);

            Assert.AreEqual(false, persistence.SavedEnabled);
        }

        /// <summary>
        /// Verifies the protected boot command for both supported deployment layouts.
        /// </summary>
        /// <param name="managedHost">Whether the service is hosted by dotnet.</param>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void StartupCommandCarriesTheAbsoluteConfigurationAndAuthorizedAccount(bool managedHost)
        {
            // Arrange
            const string entryAssembly = "MonitoringService";
            const string localClient = "2300";

            var directory   = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "Protected deployment folder"));
            var executable  = Path.Combine(directory, managedHost ? "dotnet" : "monitoring-service");
            var config      = Path.Combine(directory, "Service Settings.json");
            var application = managedHost ? Path.Combine(directory, entryAssembly + ".dll") : executable;

            // Act
            var command = HardwareMonitorServiceStartupRegistration.BuildStartupCommand(
                executable, directory, entryAssembly, config, localClient, out var applicationPath);

            // Assert
            Assert.AreEqual(application, applicationPath);
            Assert.AreEqual(executable, command.ExecutablePath);
            Assert.AreEqual(directory, command.WorkingDirectory);
            CollectionAssert.AreEqual(
                managedHost ? new[] { application, "--config", config, "--local-client", localClient }
                            : new[] { "--config", config, "--local-client", localClient },
                command.Arguments.ToArray());
        }

        /// <summary>
        /// Verifies that a missing launch target or configuration cannot produce a boot command.
        /// </summary>
        [TestMethod]
        public void IncompleteStartupCommandIsRejected()
        {
            // Arrange
            var directory = Path.GetTempPath();
            var dotnet    = Path.Combine(directory, "dotnet");
            var config    = Path.Combine(directory, "service.json");

            // Act and assert
            Assert.ThrowsExactly<ArgumentException>(() => HardwareMonitorServiceStartupRegistration.BuildStartupCommand(
                dotnet, directory, "Service", null, "2300", out _));
            Assert.ThrowsExactly<InvalidOperationException>(() => HardwareMonitorServiceStartupRegistration.BuildStartupCommand(
                null, directory, "Service", config, "2300", out _));
            Assert.ThrowsExactly<InvalidOperationException>(() => HardwareMonitorServiceStartupRegistration.BuildStartupCommand(
                dotnet, directory, null, config, "2300", out _));
        }

        /// <summary>
        /// Verifies the deployment checks for boot registration. Each platform receives its native priority.
        /// </summary>
        /// <param name="windows">Whether to use the simulated Windows platform.</param>
        /// <param name="priority">The configured startup priority.</param>
        /// <param name="taskPriority">The expected Windows process priority class, or null on Linux.</param>
        /// <param name="nice">The expected Linux nice value, or null on Windows.</param>
        [TestMethod]
        [DataRow(true , HardwareMonitorServiceStartupPriority.Low   , ProcessPriorityClass.BelowNormal, null)]
        [DataRow(true , HardwareMonitorServiceStartupPriority.Normal, ProcessPriorityClass.Normal     , null)]
        [DataRow(true , HardwareMonitorServiceStartupPriority.High  , ProcessPriorityClass.AboveNormal, null)]
        [DataRow(false, HardwareMonitorServiceStartupPriority.Low   , null                            ,  5)]
        [DataRow(false, HardwareMonitorServiceStartupPriority.Normal, null                            ,  0)]
        [DataRow(false, HardwareMonitorServiceStartupPriority.High  , null                            , -5)]
        public void BootRegistrationValidatesDeploymentAndUsesTheSelectedRegistrar(
            bool windows, HardwareMonitorServiceStartupPriority priority, ProcessPriorityClass? taskPriority, int? nice)
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory("mosaic-boot-registration-");

            try
            {
                var nested = directory.CreateSubdirectory("runtime");
                var file   = Path.Combine(nested.FullName, "runtime.dll");
                var config = Path.Combine(directory.FullName, "monitor settings.json");

                File.WriteAllText(file, "fixture");
                File.WriteAllText(config, "{}");

                var platform     = new RecordedBootPlatform(directory.FullName, windows, !windows);
                var registration = new HardwareMonitorServiceStartupRegistration("2300", platform);

                // Act
                registration.SetEnabled(true , config, priority);
                registration.SetEnabled(false, null  , priority);

                // Assert
                CollectionAssert.AreEqual(new[] { directory.FullName, nested.FullName }, platform.Directories);

                CollectionAssert.Contains(platform.Files, file);
                CollectionAssert.Contains(platform.Files, config);
                CollectionAssert.Contains(platform.Files, platform.ProcessPath);

                CollectionAssert.AreEqual(new[] { true, false }, platform.Enabled);
                CollectionAssert.AreEqual(new[] { windows, windows }, platform.WindowsRequests);

                CollectionAssert.AreEqual(
                    taskPriority.HasValue
                        ? new[] { taskPriority.Value, taskPriority.Value }
                        : Array.Empty<ProcessPriorityClass>(),
                    platform.TaskPriorities);

                CollectionAssert.AreEqual(
                    nice.HasValue ? new[] { nice.Value, nice.Value } : Array.Empty<int>(),
                    platform.NiceValues);

                CollectionAssert.AreEqual(new[] { "--config", config, "--local-client", "2300" },
                    platform.Commands[0].Arguments.ToArray());
                Assert.IsNull(platform.Commands[1]);
            }
            finally
            {
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that an untrusted nested deployment file prevents boot registration.
        /// </summary>
        [TestMethod]
        public void RejectedDeploymentIsNotPassedToTheBootRegistrar()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory("mosaic-rejected-deployment-");

            try
            {
                var nested = directory.CreateSubdirectory("runtime");
                var file   = Path.Combine(nested.FullName, "runtime.dll");
                var config = Path.Combine(directory.FullName, "settings.json");

                File.WriteAllText(file, "fixture");

                var platform     = new RecordedBootPlatform(directory.FullName, true, false) { RejectedPath = file };
                var registration = new HardwareMonitorServiceStartupRegistration("2300", platform);

                // Act and assert
                Assert.ThrowsExactly<UnauthorizedAccessException>(() => registration.SetEnabled(true, config));

                Assert.IsEmpty(platform.Enabled);
                CollectionAssert.Contains(platform.Files, file);
            }
            finally
            {
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that an unsupported platform rejects enabling startup and permits leaving it disabled.
        /// </summary>
        [TestMethod]
        public void UnsupportedPlatformDoesNotInstallABootCommand()
        {
            // Arrange
            var platform     = new RecordedBootPlatform(Path.GetTempPath(), false, false);
            var registration = new HardwareMonitorServiceStartupRegistration("2300", platform);

            // Act and assert
            registration.SetEnabled(false, null);

            Assert.ThrowsExactly<PlatformNotSupportedException>(() => registration.SetEnabled(true, null));
            Assert.IsEmpty(platform.Enabled);
            Assert.IsEmpty(platform.Files);
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Records deployment checks and simulated startup registrations.
        /// </summary>
        private sealed class RecordedBootPlatform : HardwareMonitorServiceStartupPlatform
        {
            #region Constructor

            /// <summary>
            /// Sets the deployment directory and simulated platform.
            /// </summary>
            /// <param name="directory">The private deployment directory.</param>
            /// <param name="windows">Whether Windows task registration is supported.</param>
            /// <param name="linux">Whether Linux systemd registration is supported.</param>
            internal RecordedBootPlatform(string directory, bool windows, bool linux)
            {
                ProgramDirectory = directory;
                ProcessPath      = Path.Combine(directory, "monitoring-service");
                IsWindows        = windows;
                IsLinux          = linux;
            }

            #endregion

            #region Properties

            /// <inheritdoc/>
            internal override string ProgramDirectory { get; }

            /// <inheritdoc/>
            internal override string ProcessPath { get; }

            /// <inheritdoc/>
            internal override bool IsWindows { get; }

            /// <inheritdoc/>
            internal override bool IsLinux { get; }

            /// <summary>
            /// Gets a file path that fails deployment validation.
            /// </summary>
            internal string RejectedPath { get; init; }

            /// <summary>
            /// Gets the directories checked for deployment trust.
            /// </summary>
            internal List<string> Directories { get; } = new();

            /// <summary>
            /// Gets the files checked for deployment trust.
            /// </summary>
            internal List<string> Files { get; } = new();

            /// <summary>
            /// Gets the applied enabled states in request order.
            /// </summary>
            internal List<bool> Enabled { get; } = new();

            /// <summary>
            /// Gets whether each request selected the Windows registrar.
            /// </summary>
            internal List<bool> WindowsRequests { get; } = new();

            /// <summary>
            /// Gets the startup commands in request order.
            /// </summary>
            internal List<StartupCommand> Commands { get; } = new();

            /// <summary>
            /// Gets the Windows process priority classes in request order.
            /// </summary>
            internal List<ProcessPriorityClass> TaskPriorities { get; } = new();

            /// <summary>
            /// Gets the Linux nice values in request order.
            /// </summary>
            internal List<int> NiceValues { get; } = new();

            #endregion

            #region Internal

            /// <inheritdoc/>
            internal override void ValidateFile(string path)
            {
                Files.Add(path);

                if (path == RejectedPath)
                {
                    throw new UnauthorizedAccessException("Simulated deployment rejection.");
                }
            }

            /// <inheritdoc/>
            internal override void ValidateDirectory(string path)
            {
                Directories.Add(path);
            }

            /// <inheritdoc/>
            internal override void SetWindowsBootTask(
                string name, string description, StartupCommand command, bool enabled, ProcessPriorityClass taskPriority)
            {
                WindowsRequests.Add(true);
                Enabled.Add(enabled);
                Commands.Add(command);
                TaskPriorities.Add(taskPriority);
            }

            /// <inheritdoc/>
            internal override void SetLinuxBootUnit(
                string name, string description, StartupCommand command, bool enabled, int nice)
            {
                WindowsRequests.Add(false);
                Enabled.Add(enabled);
                Commands.Add(command);
                NiceValues.Add(nice);
            }

            #endregion
        }

        /// <summary>
        /// A registration implementation that rejects all requests and optionally fails removal.
        /// </summary>
        private sealed class RejectingRegistration : IHardwareMonitorServiceStartupPriorityRegistration
        {
            #region Properties

            /// <summary>
            /// Gets the requested enabled states in the order they were applied.
            /// </summary>
            internal List<bool> Requests { get; } = new();

            /// <summary>
            /// Gets whether removing the startup registration should fail.
            /// </summary>
            internal bool FailRemoval { get; init; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public void SetEnabled(bool enabled, string configurationPath)
            {
                SetEnabled(enabled, configurationPath, HardwareMonitorServiceStartupPriority.Normal);
            }

            /// <inheritdoc/>
            public void SetEnabled(bool enabled, string configurationPath, HardwareMonitorServiceStartupPriority priority)
            {
                Requests.Add(enabled);

                if (enabled)
                {
                    throw new UnauthorizedAccessException("Writable deployment.");
                }

                if (FailRemoval)
                {
                    throw new IOException("Removal failed.");
                }
            }

            #endregion
        }

        /// <summary>
        /// Records the startup setting passed to persistence.
        /// </summary>
        private sealed class RecordedPersistence : IHardwareMonitorServiceOptionsPersistence
        {
            #region Properties

            /// <summary>
            /// Gets the saved startup setting, or <see langword="null"/> if nothing was saved.
            /// </summary>
            internal bool? SavedEnabled { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public void Save(HardwareMonitorServiceOptions options)
            {
                SavedEnabled = options.StartWithOperatingSystem;
            }

            #endregion
        }

        #endregion
    }
}
