// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using CommunityToolkit.Mvvm.Input;
using System.Net;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.ViewModels
{
    /// <summary>
    /// Verifies the behavior of connection window view model.
    /// </summary>
    [TestClass]
    public sealed class ConnectionWindowViewModelTests
    {
        #region Public

        /// <summary>
        /// Verifies that hardware-category settings use the alphabetical order of their localized display names.
        /// </summary>
        [TestMethod]
        public void HardwareCategorySettings_AreSortedAlphabetically()
        {
            // Arrange
            using var viewModel = new ConnectionWindowViewModel(
                CreateProfile(),
                false,
                null);

            // Act
            var actual = viewModel.HardwareCategorySettings.Select(item => item.DisplayName).ToArray();

            var expected = actual
                .OrderBy(
                    displayName => displayName,
                    StringComparer.Create(BlackSharp.HardwareMonitor.Localization.Culture.GetCurrent(), true))
                .ToArray();

            // Assert
            CollectionAssert.AreEqual(expected, actual);
        }

        /// <summary>
        /// Verifies that an open connection editor translates options and retains edits.
        /// </summary>
        [TestMethod]
        [DoNotParallelize] // Changes the application-wide resource culture.
        public void LanguageChangeRefreshesOpenEditorAndRetainsDraft()
        {
            var originalCulture = Culture.GetCurrent();

            try
            {
                // Arrange
                Culture.SetCurrent("en-US");

                using var viewModel = new ConnectionWindowViewModel(
                    CreateProfile(),
                    false,
                    null);

                viewModel.SelectedHardwareCategory = viewModel.HardwareCategories.First(
                    item => item.Value == HardwareSettingsCategory.Memory);

                viewModel.SelectedUpdateMode = viewModel.UpdateModes.First(
                    item => item.Value == HardwareMonitorUpdateMode.FullSnapshot);

                var row = viewModel.HardwareCategorySettings.Single(item => item.HardwareKind == HardwareKind.Memory);
                row.Polling.UseDefaultInterval    = false;
                row.Polling.IntervalMilliseconds = 250m;

                var originalTitle = viewModel.Title;
                var originalMode  = viewModel.SelectedUpdateMode.DisplayName;

                // Act
                Culture.SetCurrent("de-DE");

                // Assert
                Assert.AreEqual(LanguageResources.EditConnectionTitle, viewModel.Title);
                Assert.AreNotEqual(originalTitle, viewModel.Title);
                Assert.AreEqual(HardwareSettingsCategory.Memory, viewModel.SelectedHardwareCategory.Value);
                Assert.AreEqual(HardwareMonitorUpdateMode.FullSnapshot, viewModel.SelectedUpdateMode.Value);
                Assert.AreEqual(LanguageResources.UpdateModeFullSnapshotHeader, viewModel.SelectedUpdateMode.DisplayName);
                Assert.AreNotEqual(originalMode, viewModel.SelectedUpdateMode.DisplayName);

                Assert.AreSame(row, viewModel.HardwareCategorySettings.Single(item => item.HardwareKind == HardwareKind.Memory));

                Assert.AreEqual(250m, row.Polling.IntervalMilliseconds);
                Assert.AreEqual(LanguageResources.UseDefaultUpdateIntervalToolTip, row.Polling.UseDefaultIntervalToolTip);
            }
            finally
            {
                Culture.SetCurrent(originalCulture.Name);
            }
        }

        /// <summary>
        /// Verifies that service settings become editable after authorized configuration is loaded.
        /// </summary>
        [TestMethod]
        public void ServiceOnlyDialogRequiresLoadedConfigurationBeforeSaving()
        {
            // Arrange
            using var viewModel = new ConnectionWindowViewModel(
                CreateProfile(),
                false,
                null,
                serviceOnly: true);

            // Act
            var canSave = viewModel.AcceptCommand.CanExecute(null);

            // Assert
            Assert.IsTrue(viewModel.IsServiceOnly);
            Assert.IsFalse(viewModel.IsFullConnectionEditor);
            Assert.IsFalse(canSave);
        }

        /// <summary>
        /// Verifies that polling and rediscovery inherit their respective defaults.
        /// </summary>
        [TestMethod]
        public void HardwareCategoryRowsDisplayIndependentDefaultAndCustomIntervals()
        {
            // Arrange
            using var viewModel = new ConnectionWindowViewModel(
                CreateProfile(),
                false,
                null);

            var memory  = viewModel.HardwareCategorySettings.Single(item => item.HardwareKind == HardwareKind.Memory );
            var gpu     = viewModel.HardwareCategorySettings.Single(item => item.HardwareKind == HardwareKind.GPU    );
            var storage = viewModel.HardwareCategorySettings.Single(item => item.HardwareKind == HardwareKind.Storage);

            // Act
            var automaticGPUInterval = gpu.Rediscovery.IntervalMilliseconds;

            gpu.Rediscovery.UseDefaultInterval    = false;
            gpu.Rediscovery.IntervalMilliseconds = 12000;

            memory.Polling.UseDefaultInterval    = false;
            memory.Polling.IntervalMilliseconds = 500;
            viewModel.ServiceUpdateIntervalMilliseconds = 750;

            var automaticMemoryInterval = memory.Rediscovery.IntervalMilliseconds;
            viewModel.RediscoveryIntervalMilliseconds = 5000;

            // Assert
            Assert.AreEqual( 8000m, automaticGPUInterval                   );
            Assert.AreEqual(18000m, automaticMemoryInterval                );
            Assert.AreEqual( 5000m, memory.Rediscovery.IntervalMilliseconds);
            Assert.AreEqual(12000m, gpu.Rediscovery.IntervalMilliseconds   );
            Assert.AreEqual(  500m, memory.Polling.IntervalMilliseconds    );
            Assert.AreEqual(  750m, gpu.Polling.IntervalMilliseconds       );

            Assert.IsFalse(memory.Rediscovery.CanEditCustomInterval);
            Assert.IsTrue(gpu.Rediscovery.CanEditCustomInterval);
            Assert.IsTrue(gpu.HasRediscovery);
            Assert.IsFalse(storage.HasRediscovery);

            Assert.IsNull(storage.Rediscovery);
        }

        /// <summary>
        /// Verifies that accept stores subscription settings in connection profile.
        /// </summary>
        /// <returns>A task that completes after the profile is accepted.</returns>
        [TestMethod]
        public async Task Accept_StoresSubscriptionSettingsInConnectionProfile()
        {
            // Arrange
            HardwareMonitorConnectionProfile acceptedProfile = null;

            using var viewModel = new ConnectionWindowViewModel(
                CreateProfile(),
                false,
                null);

            viewModel.CloseRequested += (_, result) => acceptedProfile = result;

            viewModel.UpdateIntervalMilliseconds      = 750;
            viewModel.RediscoveryIntervalMilliseconds = 4000;
            viewModel.SelectedUpdateMode              = viewModel.UpdateModes.First(item =>
                item.Value == HardwareMonitorUpdateMode.FullSnapshot);

            viewModel.SelectedSecurityMode = viewModel.SecurityModes.First(item =>
                item.Value == ConnectionSecurityMode.TLSAllowUntrustedCertificate);
            viewModel.ShowHiddenSensors    = true;

            viewModel.HardwareCategorySettings.Single(item =>
                item.HardwareKind == HardwareKind.Battery).IsHardwareEnabled = false;

            var gpuRediscovery = viewModel.HardwareCategorySettings.Single(item =>
                item.HardwareKind == HardwareKind.GPU).Rediscovery;
            gpuRediscovery.UseDefaultInterval    = false;
            gpuRediscovery.IntervalMilliseconds = 12000;

            viewModel.MissingSensorValueRemovalThreshold = 12;
            viewModel.MissingSensorValueStaleThreshold   = 4;
            viewModel.SmartUpdateCycleInterval           = 3;
            viewModel.IncludeStorageSpaces               = true;
            viewModel.ExcludeUsbDevices                  = true;
            viewModel.ProbeUnknownMemorySMBusControllers = true;

            // Act
            await viewModel.AcceptCommand.ExecuteAsync(null);

            // Assert
            Assert.IsNotNull(acceptedProfile);

            Assert.AreEqual(TimeSpan.FromMilliseconds(750), acceptedProfile.SubscriptionOptions.UpdateInterval);

            Assert.AreEqual(TimeSpan.FromSeconds(4), acceptedProfile.SubscriptionOptions.RediscoveryInterval);
            Assert.AreEqual(TimeSpan.FromSeconds(12), acceptedProfile.SubscriptionOptions.HardwareOptions.ProviderRediscoveryIntervals.GPU);

            Assert.AreEqual(HardwareMonitorUpdateMode.FullSnapshot, acceptedProfile.SubscriptionOptions.UpdateMode);

            Assert.IsTrue(acceptedProfile.ConnectionOptions.UseTLS);
            Assert.IsTrue(acceptedProfile.ConnectionOptions.AllowUntrustedServerCertificate);

            Assert.IsTrue(acceptedProfile.SubscriptionOptions.IncludeHiddenSensors);

            Assert.IsFalse(acceptedProfile.SubscriptionOptions.HardwareOptions.IncludeBattery);

            Assert.AreEqual(12, acceptedProfile.SubscriptionOptions.HardwareOptions.MissingSensorValueRemovalThreshold);
            Assert.AreEqual( 4, acceptedProfile.SubscriptionOptions.HardwareOptions.MissingSensorValueStaleThreshold);

            Assert.AreEqual(3, acceptedProfile.SubscriptionOptions.HardwareOptions.SmartUpdateCycleInterval);

            Assert.IsTrue(acceptedProfile.SubscriptionOptions.HardwareOptions.IncludeStorageSpaces);
            Assert.IsTrue(acceptedProfile.SubscriptionOptions.HardwareOptions.ExcludeUsbDevices);
            Assert.IsTrue(acceptedProfile.SubscriptionOptions.HardwareOptions.ProbeUnknownMemorySMBusControllers);
        }

        /// <summary>
        /// Verifies the connection editor loads USB exclusion from the stored hardware options.
        /// </summary>
        [TestMethod]
        public void ConstructorLoadsUsbExclusionFromProfile()
        {
            // Arrange
            var profile = CreateProfile();
            profile.SubscriptionOptions.HardwareOptions.ExcludeUsbDevices = true;

            // Act
            using var viewModel = new ConnectionWindowViewModel(
                profile,
                false,
                null);

            // Assert
            Assert.IsTrue(viewModel.ExcludeUsbDevices);
        }

        /// <summary>
        /// Verifies that a new loopback profile receives the application-managed local endpoint and token.
        /// </summary>
        [TestMethod]
        public async Task Accept_AppliesManagedLocalConnectionDefaults()
        {
            // Arrange
            HardwareMonitorConnectionProfile acceptedProfile = null;

            var profile = CreateProfile(IPAddress.Loopback.ToString());

            profile.Name                                  = "Local";
            profile.ConnectionOptions.AuthenticationToken = string.Empty;

            using var viewModel = new ConnectionWindowViewModel(
                profile,
                true,
                null,
                localConnectionOptions: new HardwareMonitorConnectionOptions
                {
                    Host                = IPAddress.Loopback.ToString(),
                    Port                = 28461,
                    AuthenticationToken = new string('b', 64),
                    UseTLS              = true,
                });

            viewModel.CloseRequested += (_, result) => acceptedProfile = result;

            // Act
            await viewModel.AcceptCommand.ExecuteAsync(null);

            // Assert
            Assert.IsNotNull(acceptedProfile);

            Assert.AreEqual(28461              , acceptedProfile.ConnectionOptions.Port               );
            Assert.AreEqual(new string('b', 64), acceptedProfile.ConnectionOptions.AuthenticationToken);

            Assert.IsTrue(acceptedProfile.ConnectionOptions.UseTLS);
        }

        /// <summary>
        /// Verifies that category selection is based on enum values.
        /// </summary>
        [TestMethod]
        public void CategorySelectionUsesEnumValues()
        {
            // Arrange
            using var viewModel = new ConnectionWindowViewModel(
                CreateProfile(),
                false,
                null);

            // Act
            viewModel.SelectedConnectionCategory = viewModel.ConnectionCategories.First(item =>
                item.Value == ConnectionSettingsCategory.Security);
            viewModel.SelectedHardwareCategory = viewModel.HardwareCategories.First(item =>
                item.Value == HardwareSettingsCategory.Network);
            viewModel.SelectedServerCategory = viewModel.ServerCategories.First(item =>
                item.Value == ServerSettingsCategory.Credentials);

            // Assert
            Assert.IsTrue(viewModel.IsSecurityCategorySelected);
            Assert.IsTrue(viewModel.IsNetworkCategorySelected);
            Assert.IsTrue(viewModel.IsServerCredentialsCategorySelected);

            Assert.IsFalse(viewModel.IsConnectionCategorySelected);
            Assert.IsFalse(viewModel.IsSensorCategorySelected);
            Assert.IsFalse(viewModel.IsServerGeneralCategorySelected);
        }

        /// <summary>
        /// Verifies that hardware and service categories select their corresponding content.
        /// </summary>
        [TestMethod]
        public void DedicatedHardwareAndServiceCategoriesSelectTheirContent()
        {
            // Arrange
            using var viewModel = new ConnectionWindowViewModel(
                CreateProfile(),
                false,
                null);

            // Act
            viewModel.SelectedHardwareCategory = viewModel.HardwareCategories.Single(item =>
                item.Value == HardwareSettingsCategory.HardwareCategories);
            viewModel.SelectedServerCategory = viewModel.ServerCategories.Single(item =>
                item.Value == ServerSettingsCategory.Diagnostics);

            // Assert
            Assert.IsTrue(viewModel.IsHardwareCategoriesCategorySelected);
            Assert.IsFalse(viewModel.IsSensorCategorySelected);
            Assert.IsTrue(viewModel.IsServerDiagnosticsCategorySelected);
            Assert.IsFalse(viewModel.IsServerGeneralCategorySelected);

            // Act
            viewModel.SelectedServerCategory = viewModel.ServerCategories.Single(item =>
                item.Value == ServerSettingsCategory.ServicePermissions);

            // Assert
            Assert.IsTrue(viewModel.IsServerServicePermissionsCategorySelected);
            Assert.IsFalse(viewModel.IsServerDiagnosticsCategorySelected);

            // Act
            viewModel.SelectedServerCategory = viewModel.ServerCategories.Single(item =>
                item.Value == ServerSettingsCategory.SensorHistory);

            // Assert
            Assert.IsTrue(viewModel.IsServerSensorHistoryCategorySelected);
            Assert.IsFalse(viewModel.IsServerServicePermissionsCategorySelected);
        }

        /// <summary>
        /// Verifies that accept rejects rediscovery interval below update interval.
        /// </summary>
        /// <returns>A task that completes after validation.</returns>
        [TestMethod]
        public async Task Accept_RejectsRediscoveryIntervalBelowUpdateInterval()
        {
            // Arrange
            HardwareMonitorConnectionProfile acceptedProfile = null;

            using var viewModel = new ConnectionWindowViewModel(
                CreateProfile(),
                false,
                null);

            viewModel.CloseRequested += (_, result) => acceptedProfile = result;

            viewModel.UpdateIntervalMilliseconds      = 1000;
            viewModel.RediscoveryIntervalMilliseconds = 999;

            // Act
            await viewModel.AcceptCommand.ExecuteAsync(null);

            // Assert
            Assert.IsNull(acceptedProfile);
        }

        /// <summary>
        /// Verifies that local administrator can update service configuration.
        /// </summary>
        /// <returns>A task that completes after the service configuration request.</returns>
        [TestMethod]
        public async Task LocalAdministrator_CanUpdateServiceConfiguration()
        {
            // Arrange
            HardwareMonitorConnectionProfile acceptedProfile = null;

            var profile = CreateProfile(IPAddress.Loopback.ToString());
            profile.ConnectionOptions.Port = 28461;

            var client  = new AdministrationClient
            {
                ServiceConfiguration = new HardwareMonitorServiceConfiguration
                {
                    Language                 = "de-DE",
                    LogLevel                 = LogLevel.Debug,
                    Host                     = IPAddress.Loopback.ToString(),
                    Port                     = 28462,
                    ServiceUpdateInterval    = TimeSpan.FromMilliseconds(500),
                    SensorHistoryRecording   = new SensorHistoryRecordingOptions
                    {
                        Enabled            = false,
                        ProviderID         = SensorHistoryRecordingOptions.SQLiteProviderID,
                        SamplingInterval   = TimeSpan.FromSeconds(20),
                        Retention          = TimeSpan.FromDays(15),
                        SQLiteDatabasePath = "custom-history.db",
                    },
                    KeepServiceRunningOnExit = false,
                    AllowRemoteConnections   = false,
                },
            };

            using var session = CreateSession(profile, client);

            using var viewModel = new ConnectionWindowViewModel(
                profile,
                false,
                session);

            viewModel.CloseRequested += (_, result) => acceptedProfile = result;

            var loadedConnectionPort = viewModel.Port;
            var loadedServicePort    = viewModel.ServicePort;
            var loadedLogLevel       = viewModel.SelectedLogLevel.Value;
            var followsServiceUpdate = viewModel.FollowServiceUpdateInterval;
            var customIntervalLocked = !viewModel.CanSetRecordingInterval;

            viewModel.Port                        = 28463;
            viewModel.ServicePort                 = 28464;
            viewModel.KeepServiceRunningOnExit    = true;
            viewModel.StartWithOperatingSystem    = true;
            viewModel.AllowRemoteConnections      = true;
            viewModel.ServerUseTLS                = true;
            viewModel.ServerCertificatePath       = "server.pfx";
            viewModel.ServerCertificatePassword   = "secret";
            viewModel.SelectedServiceLanguage     = viewModel.SupportedLanguages.First(language => language.Name == "en-US");
            viewModel.SelectedLogLevel            = viewModel.LogLevels.First(item => item.Value == LogLevel.Warn);
            viewModel.EnableIoctlLogging          = true;
            viewModel.RecordSensorHistory         = true;
            viewModel.FollowServiceUpdateInterval = false;
            viewModel.RecordingIntervalSeconds    = 2.5m;
            viewModel.RecordingRetentionDays      = 90;

            var cpuInterval = viewModel.HardwareCategorySettings.Single(
                item => item.HardwareKind == HardwareKind.CPU).Polling;

            cpuInterval.UseDefaultInterval   = false;
            cpuInterval.IntervalMilliseconds = 100;

            // Act
            await viewModel.AcceptCommand.ExecuteAsync(null);

            // Assert
            Assert.IsTrue(viewModel.CanConfigureRemoteConnections);

            Assert.AreEqual(28461m, loadedConnectionPort);
            Assert.AreEqual(28462m, loadedServicePort);
            Assert.AreEqual(LogLevel.Debug, loadedLogLevel);

            Assert.IsTrue(followsServiceUpdate);
            Assert.IsTrue(customIntervalLocked);
            Assert.IsTrue(viewModel.CanSetRecordingInterval);

            Assert.IsNotNull(acceptedProfile);
            Assert.IsNotNull(client.UpdatedServiceConfiguration);

            Assert.AreEqual(28463, acceptedProfile.ConnectionOptions.Port);
            Assert.AreEqual(28464, client.UpdatedServiceConfiguration.Port);
            Assert.AreEqual("en-US", client.UpdatedServiceConfiguration.Language);
            Assert.AreEqual(LogLevel.Warn, client.UpdatedServiceConfiguration.LogLevel);

            Assert.IsTrue(client.UpdatedServiceConfiguration.EnableIoctlLogging);
            Assert.IsTrue(client.UpdatedServiceConfiguration.KeepServiceRunningOnExit);
            Assert.IsTrue(client.UpdatedServiceConfiguration.StartWithOperatingSystem);
            Assert.IsTrue(client.UpdatedServiceConfiguration.AllowRemoteConnections);
            Assert.IsTrue(client.UpdatedServiceConfiguration.UseTLS);
            Assert.IsTrue(client.UpdatedServiceConfiguration.SensorHistoryRecording.Enabled);
            Assert.IsFalse(client.UpdatedServiceConfiguration.SensorHistoryRecording.FollowServiceUpdateInterval);

            Assert.AreEqual(
                TimeSpan.FromSeconds(2.5),
                client.UpdatedServiceConfiguration.SensorHistoryRecording.SamplingInterval);

            Assert.AreEqual(
                TimeSpan.FromDays(90),
                client.UpdatedServiceConfiguration.SensorHistoryRecording.Retention);

            Assert.AreEqual(
                "custom-history.db",
                client.UpdatedServiceConfiguration.SensorHistoryRecording.SQLiteDatabasePath);

            Assert.AreEqual("server.pfx", client.UpdatedServiceConfiguration.ServerCertificatePath    );
            Assert.AreEqual("secret"    , client.UpdatedServiceConfiguration.ServerCertificatePassword);
            Assert.AreEqual(
                TimeSpan.FromMilliseconds(100),
                client.UpdatedServiceConfiguration.HardwareCategoryUpdateIntervals.CPU);
        }

        /// <summary>
        /// Verifies that saving service settings preserves the loaded language preference.
        /// </summary>
        /// <param name="localTransport">Whether the profile connects through local IPC.</param>
        /// <param name="language">The saved service language. An empty value inherits the application language.</param>
        /// <param name="offersApplicationLanguage">Whether the language list offers inheritance.</param>
        [TestMethod]
        [DataRow(true , ""     , true )]
        [DataRow(true , "de-DE", true )]
        [DataRow(false, ""     , true )]
        [DataRow(false, "de-DE", false)]
        public async Task SavingServiceSettingsPreservesLanguagePreference(bool localTransport, string language, bool offersApplicationLanguage)
        {
            // Arrange
            var profile = CreateProfile();
            profile.ConnectionOptions.UseLocalTransport = localTransport;

            var client = new AdministrationClient
            {
                ServiceConfiguration = new HardwareMonitorServiceConfiguration { Language = language },
            };

            using var session   = CreateSession(profile, client);
            using var viewModel = new ConnectionWindowViewModel(profile, false, session, serviceOnly: true);

            // Act
            viewModel.ServiceUpdateIntervalMilliseconds = 1250;
            await viewModel.AcceptCommand.ExecuteAsync(null);

            // Assert
            Assert.AreEqual(language, viewModel.SelectedServiceLanguage.Name);
            Assert.AreEqual(offersApplicationLanguage, viewModel.ServiceLanguages.Any(item => item.IsApplicationLanguage));

            Assert.IsNotNull(client.UpdatedServiceConfiguration);
            Assert.AreEqual(language, client.UpdatedServiceConfiguration.Language);
        }

        /// <summary>
        /// Verifies authorization rules for remote connection access settings.
        /// </summary>
        [TestMethod]
        public void RemoteAdministrator_CannotConfigureRemoteConnectionAccess()
        {
            // Arrange
            var profile = CreateProfile("monitor.example.test");
            var client  = new AdministrationClient();

            // Act
            using var session = CreateSession(profile, client);

            using var viewModel = new ConnectionWindowViewModel(
                profile,
                false,
                session);

            // Assert
            Assert.IsFalse(viewModel.CanConfigureRemoteConnections);
        }

        /// <summary>
        /// Verifies that a remote administrator can configure operating-system startup.
        /// </summary>
        /// <returns>A task that completes after the startup preference is applied.</returns>
        [TestMethod]
        public async Task RemoteAdministrator_CanConfigureOperatingSystemStartup()
        {
            // Arrange
            var profile = CreateProfile("monitor.example.test");
            var client  = new AdministrationClient();

            using var session = CreateSession(profile, client);

            using var viewModel = new ConnectionWindowViewModel(
                profile,
                false,
                session);

            Assert.HasCount(1, viewModel.ServiceCredentials);

            // Act
            viewModel.StartWithOperatingSystem = true;
            await viewModel.AcceptCommand.ExecuteAsync(null);

            // Assert
            Assert.IsNotNull(client.UpdatedServiceConfiguration);

            Assert.IsTrue(client.UpdatedServiceConfiguration.StartWithOperatingSystem);
        }

        /// <summary>
        /// Verifies that the editor loads the saved priority. Updates to unsupported hosts leave the priority unset.
        /// </summary>
        /// <param name="supportsPriority">Whether the service returns an autostart priority.</param>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task ServiceStartupPriorityRoundTripsOnlyForSupportedHosts(bool supportsPriority)
        {
            // Arrange
            var profile = CreateProfile();
            var client  = new AdministrationClient
            {
                ServiceConfiguration = new HardwareMonitorServiceConfiguration
                {
                    ServiceStartupPriority = supportsPriority ? HardwareMonitorServiceStartupPriority.Low : null,
                },
            };

            using var session = CreateSession(profile, client);
            using var model   = new ConnectionWindowViewModel(profile, false, session, serviceOnly: true);

            var initialPriority = model.SelectedServiceStartupPriority.Value;
            var highPriority    = model.ServiceStartupPriorities.Single(
                item => item.Value == HardwareMonitorServiceStartupPriority.High);

            // Act
            model.StartWithOperatingSystem       = true;
            model.SelectedServiceStartupPriority = highPriority;

            await model.AcceptCommand.ExecuteAsync(null);

            // Assert
            Assert.AreEqual(supportsPriority, model.IsServiceStartupPriorityAvailable);
            Assert.AreEqual(
                supportsPriority ? HardwareMonitorServiceStartupPriority.Low : HardwareMonitorServiceStartupPriority.Normal,
                initialPriority);

            Assert.IsNotNull(client.UpdatedServiceConfiguration);

            Assert.AreEqual(
                supportsPriority ? HardwareMonitorServiceStartupPriority.High : (HardwareMonitorServiceStartupPriority?)null,
                client.UpdatedServiceConfiguration.ServiceStartupPriority);
        }

        /// <summary>
        /// Verifies that service influence policy controls which administrator settings are editable.
        /// </summary>
        [TestMethod]
        public void ServiceInfluencePolicyMakesDisallowedAdministratorSettingsReadOnly()
        {
            // Arrange
            var profile = CreateProfile(IPAddress.Loopback.ToString());
            var client = new AdministrationClient
            {
                Capabilities = new HardwareMonitorProtocolCapabilities
                {
                    InfluencePolicy = HardwareMonitorServiceInfluencePolicy.None,
                },
            };

            // Act
            using var session = CreateSession(profile, client);

            using var viewModel = new ConnectionWindowViewModel(
                profile,
                false,
                session);

            // Assert
            Assert.IsFalse(session.CanConfigureHardware);
            Assert.IsFalse(session.CanConfigureServiceUpdate);
            Assert.IsFalse(session.CanManageCredentials);
            Assert.IsFalse(session.CanManageServiceConfiguration);
            Assert.IsFalse(session.CanManageApplicationUpdates);
            Assert.IsFalse(viewModel.CanManageServiceConfiguration);
        }

        /// <summary>
        /// Verifies that service and credential changes use the atomic administration request.
        /// </summary>
        /// <returns>
        /// A task that completes after the combined administration request.
        /// </returns>
        [TestMethod]
        public async Task ServiceAndCredentialChangesUseTheAtomicAdministrationRequest()
        {
            // Arrange
            var profile = CreateProfile(IPAddress.Loopback.ToString());
            var client  = new AdministrationClient();

            // Act
            using var session = CreateSession(profile, client);

            using var viewModel = new ConnectionWindowViewModel(
                profile,
                false,
                session);

            // Assert
            Assert.HasCount(1, viewModel.ServiceCredentials);

            viewModel.KeepServiceRunningOnExit         = true;
            viewModel.ServiceCredentials.Single().Name = "Updated local credential";

            await viewModel.AcceptCommand.ExecuteAsync(null);

            Assert.AreEqual(1                         , client.CombinedUpdateCount             );
            Assert.AreEqual(0                         , client.CredentialUpdateCount           );
            Assert.AreEqual("Updated local credential", client.UpdatedCredentials.Single().Name);
        }

        /// <summary>
        /// Verifies all bindable editor values and category-dependent presentation properties.
        /// </summary>
        [TestMethod]
        public void BindablePropertiesRoundTripAndNotifyDependentState()
        {
            // Arrange
            bool cancelled = false;

            using var viewModel = new ConnectionWindowViewModel(
                CreateProfile(),
                true,
                null);

            viewModel.CloseRequested += (_, _) => cancelled = true;

            viewModel.AllowRemoteConnections               = true;
            viewModel.AuthenticationToken                  = null;
            viewModel.ExcludeInactiveNetworkAdapters       = true;
            viewModel.ExcludeVirtualNetworkAdapters        = true;
            viewModel.ExcludeHiddenOrFilterNetworkAdapters = true;
            viewModel.Host                                 = " host ";

            foreach (var item in viewModel.HardwareCategorySettings.Where(item => item.CanChangeHardwareSelection))
            {
                item.IsHardwareEnabled = false;
            }

            // Act and assert
            viewModel.KeepServiceRunningOnExit            = true;
            viewModel.StartWithOperatingSystem            = true;
            viewModel.UpdateWithoutSubscribers            = false;
            viewModel.MaximumConnectionAttempts           = 8;
            viewModel.MissingSensorValueRemovalThreshold  = 9;
            viewModel.MissingSensorValueStaleThreshold    = 6;
            viewModel.Name                                = " name ";
            viewModel.Port                                = 1234;
            viewModel.RediscoveryIntervalMilliseconds     = 5000;
            viewModel.ServerCertificatePassword           = null;
            viewModel.ServerCertificatePath               = null;
            viewModel.ServerUseTLS                        = true;
            viewModel.ServiceHost                         = null;
            viewModel.ServiceUpdateIntervalMilliseconds   = 750;
            viewModel.ShowHiddenSensors                   = true;
            viewModel.SmartUpdateCycleInterval            = 4;
            viewModel.ForceStorageWakeup                  = true;
            viewModel.IncludeStorageSpaces                = true;
            viewModel.ExcludeUsbDevices                   = true;
            viewModel.UpdateIntervalMilliseconds          = 1000;
            viewModel.SelectedUpdateMode                  = null;
            viewModel.SelectedSecurityMode                = null;
            viewModel.SelectedServiceLanguage             = null;

            Assert.IsTrue(viewModel.AllowRemoteConnections);

            Assert.AreEqual(string.Empty, viewModel.AuthenticationToken);

            Assert.IsTrue(viewModel.ExcludeInactiveNetworkAdapters);
            Assert.IsTrue(viewModel.ExcludeVirtualNetworkAdapters);
            Assert.IsTrue(viewModel.ExcludeHiddenOrFilterNetworkAdapters);

            Assert.AreEqual(" host ", viewModel.Host);

            Assert.IsTrue(viewModel.HardwareCategorySettings
                .Where(item => item.CanChangeHardwareSelection)
                .All(item => !item.IsHardwareEnabled));

            Assert.IsFalse(viewModel.CanConfigureNetworkFilters);

            Assert.IsTrue(viewModel.KeepServiceRunningOnExit);
            Assert.IsTrue(viewModel.StartWithOperatingSystem);

            Assert.IsFalse(viewModel.UpdateWithoutSubscribers);

            Assert.AreEqual(8m          , viewModel.MaximumConnectionAttempts         );
            Assert.AreEqual(9m          , viewModel.MissingSensorValueRemovalThreshold);
            Assert.AreEqual(6m          , viewModel.MissingSensorValueStaleThreshold  );
            Assert.AreEqual(" name "    , viewModel.Name                              );
            Assert.AreEqual(1234m       , viewModel.Port                              );
            Assert.AreEqual(5000m       , viewModel.RediscoveryIntervalMilliseconds   );
            Assert.AreEqual(string.Empty, viewModel.ServerCertificatePassword         );
            Assert.AreEqual(string.Empty, viewModel.ServerCertificatePath             );

            Assert.IsTrue(viewModel.IsServerTLSConfigurationVisible);

            Assert.AreEqual(string.Empty, viewModel.ServiceHost                      );
            Assert.AreEqual(750m        , viewModel.ServiceUpdateIntervalMilliseconds);

            Assert.IsTrue(viewModel.ShowHiddenSensors);

            Assert.AreEqual(4m, viewModel.SmartUpdateCycleInterval);

            Assert.IsTrue(viewModel.ForceStorageWakeup);
            Assert.IsTrue(viewModel.IncludeStorageSpaces);
            Assert.IsTrue(viewModel.ExcludeUsbDevices);

            Assert.AreEqual(string.Empty                      , viewModel.StatusText                );
            Assert.AreEqual(1000m                             , viewModel.UpdateIntervalMilliseconds);
            Assert.AreEqual(HardwareMonitorUpdateMode.Delta   , viewModel.SelectedUpdateMode.Value  );
            Assert.AreEqual(ConnectionSecurityMode.Unencrypted, viewModel.SelectedSecurityMode.Value);

            Assert.IsNull(viewModel.SelectedServiceLanguage);

            Assert.IsFalse(viewModel.IsServerSettingsAvailable);
            Assert.IsFalse(viewModel.CanConfigureServiceUpdate);
            Assert.IsFalse(viewModel.CanManageCredentials);
            Assert.IsFalse(viewModel.CanManageServiceConfiguration);
            Assert.IsFalse(viewModel.CanConfigureRemoteConnections);

            Assert.AreEqual(string.Empty, viewModel.AccessRole);

            Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.PrimaryActionHeader));
            Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.Title));
            Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.AuthenticationTokenVisibilityHeader));

            viewModel.ToggleAuthenticationTokenVisibilityCommand.Execute(null);

            Assert.IsTrue(viewModel.IsAuthenticationTokenVisible);

            Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.AuthenticationTokenVisibilityHeader));

            foreach (var category in viewModel.ConnectionCategories)
            {
                viewModel.SelectedConnectionCategory = category;
                _                                    = viewModel.IsConnectionCategorySelected;
                _                                    = viewModel.IsSecurityCategorySelected;
                _                                    = viewModel.IsAdvancedCategorySelected;
            }

            foreach (var category in viewModel.HardwareCategories)
            {
                viewModel.SelectedHardwareCategory = category;
                _                                  = viewModel.IsSensorCategorySelected;
                _                                  = viewModel.IsStorageCategorySelected;
                _                                  = viewModel.IsNetworkCategorySelected;
            }

            foreach (var category in viewModel.ServerCategories)
            {
                viewModel.SelectedServerCategory = category;
                _                                = viewModel.IsServerGeneralCategorySelected;
                _                                = viewModel.IsServerNetworkCategorySelected;
                _                                = viewModel.IsServerCredentialsCategorySelected;
            }

            foreach (var mode in viewModel.SecurityModes)
            {
                viewModel.SelectedSecurityMode = mode;
                _                              = viewModel.IsUntrustedCertificateWarningVisible;
            }

            viewModel.AllowServiceUpdateIntervalChanges = false;
            viewModel.AllowHardwareMonitoringChanges    = false;
            viewModel.AllowServiceConfigurationChanges  = false;
            viewModel.AllowCredentialChanges            = false;
            viewModel.AllowServiceRestart               = false;
            viewModel.AllowServiceShutdown              = false;
            viewModel.AllowApplicationUpdates           = false;

            Assert.IsFalse(viewModel.AllowServiceUpdateIntervalChanges);
            Assert.IsFalse(viewModel.AllowHardwareMonitoringChanges);
            Assert.IsFalse(viewModel.AllowServiceConfigurationChanges);
            Assert.IsFalse(viewModel.AllowCredentialChanges);
            Assert.IsFalse(viewModel.AllowServiceRestart);
            Assert.IsFalse(viewModel.AllowServiceShutdown);
            Assert.IsFalse(viewModel.AllowApplicationUpdates);

            viewModel.CancelCommand.Execute(null);

            Assert.IsTrue(cancelled);
        }

        /// <summary>
        /// Verifies that connection probes report success and transport failures.
        /// </summary>
        [TestMethod]
        public async Task TestConnectionReportsSuccessAndFailure()
        {
            // Arrange
            var clientFactory = new ProbeClientFactory();

            using var viewModel = new ConnectionWindowViewModel(CreateProfile(), false, null, clientFactory);

            // Act and assert
            await viewModel.TestConnectionCommand.ExecuteAsync(null);

            Assert.AreEqual(1, clientFactory.ProbeCount);

            Assert.IsFalse(viewModel.IsBusy);
            Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.StatusText));

            await viewModel.TestConnectionCommand.ExecuteAsync(null);

            Assert.AreEqual(2, clientFactory.ProbeCount);

            Assert.IsTrue(viewModel.StatusText.Contains("probe failed", StringComparison.Ordinal));
        }

        /// <summary>
        /// Verifies profile validation at every independently editable connection boundary.
        /// </summary>
        [TestMethod]
        public async Task AcceptReportsEveryConnectionValidationFailure()
        {
            // Arrange
            int accepted = 0;

            using var viewModel = new ConnectionWindowViewModel(
                CreateProfile(),
                false,
                null);

            viewModel.CloseRequested += (_, _) => ++accepted;

            viewModel.Name = " ";
            await viewModel.AcceptCommand.ExecuteAsync(null);
            viewModel.Name = "Valid";

            viewModel.Host = " ";
            await viewModel.AcceptCommand.ExecuteAsync(null);
            viewModel.Host = "remote.example";

            viewModel.Port = 0;
            await viewModel.AcceptCommand.ExecuteAsync(null);
            viewModel.Port = HardwareMonitorProtocolDefaults.Port;

            viewModel.AuthenticationToken = " ";
            await viewModel.AcceptCommand.ExecuteAsync(null);
            viewModel.AuthenticationToken = new string('a', 64);

            viewModel.MaximumConnectionAttempts = 0;
            await viewModel.AcceptCommand.ExecuteAsync(null);
            viewModel.MaximumConnectionAttempts = 5;

            viewModel.UpdateIntervalMilliseconds = 0;
            await viewModel.AcceptCommand.ExecuteAsync(null);
            viewModel.UpdateIntervalMilliseconds = 1000;

            viewModel.RediscoveryIntervalMilliseconds = -1;
            await viewModel.AcceptCommand.ExecuteAsync(null);
            viewModel.RediscoveryIntervalMilliseconds = 0;

            viewModel.MissingSensorValueRemovalThreshold = -1;
            await viewModel.AcceptCommand.ExecuteAsync(null);
            viewModel.MissingSensorValueRemovalThreshold = 3;

            viewModel.MissingSensorValueStaleThreshold = -1;
            await viewModel.AcceptCommand.ExecuteAsync(null);
            viewModel.MissingSensorValueStaleThreshold = 2;

            // Act
            viewModel.SmartUpdateCycleInterval = 0;
            await viewModel.AcceptCommand.ExecuteAsync(null);

            // Assert
            Assert.AreEqual(0, accepted);

            Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.StatusText));
        }

        /// <summary>
        /// Verifies that a connection editor requires a profile.
        /// </summary>
        [TestMethod]
        public void Constructor_RejectsMissingProfile()
        {
            // Arrange
            HardwareMonitorConnectionProfile profile = null;

            // Act
            var exception = Assert.ThrowsExactly<ArgumentNullException>(() =>
                new ConnectionWindowViewModel(profile, false, null));

            // Assert
            Assert.AreEqual(nameof(profile), exception.ParamName);
        }

        /// <summary>
        /// Verifies authorized session administration forwards every supported operation and rediscovers hardware.
        /// </summary>
        [TestMethod]
        public async Task SessionAdministrationOperationsReachAuthorizedClient()
        {
            // Arrange
            var profile = CreateProfile(IPAddress.Loopback.ToString());
            var client  = new AdministrationClient();

            using var session = CreateSession(profile, client);

            var configuration = new HardwareMonitorServiceConfiguration
            {
                ServiceUpdateInterval = TimeSpan.FromMilliseconds(600),
            };
            var credentials = new[]
            {
                new HardwareMonitorCredentialUpdate
                {
                    ID      = "credential",
                    Name    = "Credential",
                    Role    = HardwareMonitorAccessRole.Local,
                    Enabled = true,
                },
            };

            await session.SetServiceUpdateIntervalAsync(TimeSpan.FromMilliseconds(550), CancellationToken.None);

            var categoryIntervals = new HardwareCategoryUpdateIntervals
            {
                CPU     = TimeSpan.FromMilliseconds(100),
                Storage = TimeSpan.FromSeconds(30),
            };

            await session.SetHardwareCategoryUpdateIntervalsAsync(categoryIntervals, CancellationToken.None);

            // Act and assert
            Assert.AreEqual(TimeSpan.FromMilliseconds(550), session.ServiceUpdateInterval);
            Assert.AreEqual(TimeSpan.FromMilliseconds(100), session.HardwareCategoryUpdateIntervals.CPU);
            Assert.AreEqual(TimeSpan.FromSeconds(30)      , client.HardwareCategoryUpdateIntervals.Storage);

            Assert.IsNotNull(await session.GetServiceConfigurationAsync(CancellationToken.None));

            await session.UpdateServiceConfigurationAsync(configuration, CancellationToken.None);
            await session.UpdateCredentialsAsync(credentials, CancellationToken.None);
            await session.UpdateServiceConfigurationAndCredentialsAsync(configuration, credentials, CancellationToken.None);

            Assert.AreSame(configuration, client.UpdatedServiceConfiguration);
            Assert.AreSame(credentials, client.UpdatedCredentials);

            Assert.AreEqual(1, client.CredentialUpdateCount);
            Assert.AreEqual(1, client.CombinedUpdateCount  );

            Assert.IsNotNull(await session.GetHardwareReportAsync(HardwareMonitorReportKind.Standard, CancellationToken.None));

            session.ApplyHardwareSettings(
                true,
                new HardwareMonitorHardwareOptions
                {
                    IncludeBattery    = false,
                    ExcludeUsbDevices = true,
                });

            Assert.AreEqual(1, client.HardwareUpdateCount);
            Assert.AreEqual(1, client.DiscoveryCount);
            Assert.IsTrue(client.IncludeHiddenSensors);

            Assert.IsFalse(client.HardwareOptions.IncludeBattery);
            Assert.IsTrue(client.HardwareOptions.ExcludeUsbDevices);

            session.ApplyTemperatureUnit(TemperatureUnit.Kelvin);
            session.ApplyConnectionProfile(null);
            session.SetActive(true);
            session.SetActive(false);
        }

        /// <summary>
        /// Verifies that accepted restart and shutdown requests produce different session states.
        /// </summary>
        [TestMethod]
        public async Task ServiceShutdownPausesAutomaticReconnectAfterSuccessfulRequest()
        {
            // Arrange
            var client = new AdministrationClient();
            using var session = CreateSession(CreateProfile(), client);
            await session.StartAsync();

            // Act
            var restart = await session.RestartServiceAsync(CancellationToken.None);
            var connectedAfterRestart = session.IsConnected;
            var restartStatus = session.StatusText;
            var shutdown = await session.ShutdownServiceAsync(CancellationToken.None);

            // Assert
            Assert.IsTrue(restart.IsSuccess);
            Assert.IsTrue(connectedAfterRestart);
            Assert.AreEqual(LanguageResources.ServiceRestartRequestedStatus, restartStatus);
            Assert.IsTrue(shutdown.IsSuccess);
            Assert.AreEqual(1, client.RestartRequests);
            Assert.AreEqual(1, client.ShutdownRequests);
            Assert.AreEqual(LanguageResources.ServiceShutdownStatus, session.StatusText);
            Assert.IsFalse(session.IsConnected);
            Assert.IsFalse(session.IsConnecting);
            Assert.IsTrue(session.IsReconnectLimitReached);
        }

        /// <summary>
        /// Checks that a transport error from restart or shutdown appears in the session status without disconnecting the client.
        /// </summary>
        [TestMethod]
        public async Task ServiceControlTransportFailureKeepsTheSessionConnected()
        {
            // Arrange
            const string Error = "Test transport rejected service control.";
            var client = new AdministrationClient { ServiceControlFailure = new IOException(Error) };
            using var session = CreateSession(CreateProfile(), client);
            await session.StartAsync();

            // Act
            var restart = await session.RestartServiceAsync(CancellationToken.None);
            var restartStatus = session.StatusText;
            var shutdown = await session.ShutdownServiceAsync(CancellationToken.None);

            // Assert
            Assert.IsFalse(restart.IsSuccess);
            Assert.IsFalse(shutdown.IsSuccess);
            Assert.AreEqual(Error, restart.Message);
            Assert.AreEqual(Error, shutdown.Message);
            Assert.AreEqual(HardwareMonitorTranslation.ServiceControlFailed(Error), restartStatus);
            Assert.AreEqual(HardwareMonitorTranslation.ServiceControlFailed(Error), session.StatusText);
            Assert.IsTrue(session.IsConnected);
            Assert.IsFalse(session.IsReconnectLimitReached);
        }

        /// <summary>
        /// Verifies that stopped or unconnected sessions do not forward service-control requests.
        /// </summary>
        [TestMethod]
        public async Task DisconnectedSessionRejectsServiceControl()
        {
            // Arrange
            var client = new AdministrationClient();
            using var session = CreateSession(CreateProfile(), client);

            // Act and assert
            await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
                session.RestartServiceAsync(CancellationToken.None));
            await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
                session.ShutdownServiceAsync(CancellationToken.None));

            // Assert
            Assert.AreEqual(0, client.RestartRequests);
            Assert.AreEqual(0, client.ShutdownRequests);
        }

        /// <summary>
        /// Verifies that the editor submits only new, changed and deleted rules for the selected sensor.
        /// </summary>
        [TestMethod]
        public async Task WarningEditorSavesItsSelectiveChangesAndCloses()
        {
            // Arrange
            var client = new AdministrationClient();
            var existing = new SensorWarningRule
            {
                HardwareID = "test-device",
                SensorID   = "temperature",
                Threshold  = 65,
            };

            var updatedRule   = existing.Clone();
            var unchangedRule = existing.Clone();
            var deletedRule   = existing.Clone();
            var unrelatedRule = existing.Clone();
            updatedRule.ID    = "edit";
            unchangedRule.ID  = "keep";
            deletedRule.ID    = "delete";
            unrelatedRule.ID        = "unrelated";
            unrelatedRule.SensorID  = "other";
            client.WarningRules.AddRange([updatedRule, unchangedRule, deletedRule, unrelatedRule]);

            using var session = CreateSession(CreateProfile(), client);
            var node = HardwareTreeNodeViewModel.CreateHardwareNode(
                new HardwareModel
                {
                    HardwareID = "test-device",
                    Sensors =
                    [
                        new SensorModel { SensorID = "temperature", SensorKind = SensorKind.Temperature, Value = 92 },
                    ],
                },
                client,
                TemperatureUnit.Celsius);

            var sensor = node.Children.SelectMany(group => group.Children).Single();
            var editor = new SensorWarningWindowViewModel(session, sensor);
            int closeRequests = 0;
            editor.CloseRequested += (_, _) => ++closeRequests;
            await editor.LoadAsync();

            // Act
            editor.Rules.Single(rule => rule.ID == updatedRule.ID).Threshold = 80;
            editor.RemoveRuleCommand.Execute(editor.Rules.Single(rule => rule.ID == deletedRule.ID));
            editor.AddRuleCommand.Execute(null);
            var newRule = editor.Rules.Single(rule => rule.ID != updatedRule.ID && rule.ID != unchangedRule.ID);
            await editor.SaveAndCloseAsync();

            // Assert
            Assert.IsTrue(editor.CanEdit);
            Assert.IsFalse(editor.IsBusy);
            Assert.AreEqual(string.Empty, editor.StatusText);
            Assert.AreEqual(1, closeRequests);
            CollectionAssert.AreEqual(new[] { deletedRule.ID }, client.RemovedWarningRuleIDs);
            CollectionAssert.AreEquivalent(new[] { updatedRule.ID, newRule.ID }, client.SavedWarningRuleIDs);
            Assert.AreEqual(80.0, client.WarningRules.Single(rule => rule.ID == updatedRule.ID).Threshold);
            Assert.AreEqual(92.0, client.WarningRules.Single(rule => rule.ID == newRule.ID).Threshold);
            Assert.AreSame(unrelatedRule, client.WarningRules.Single(rule => rule.ID == unrelatedRule.ID));
        }

        /// <summary>
        /// Checks that a rejected configuration save leaves the editor open with its changes available for retry.
        /// </summary>
        [TestMethod]
        public async Task UnsuccessfulServiceSettingsAreRetainedForRetry()
        {
            // Arrange
            const string Error = "Service settings could not be persisted.";
            var profile = CreateProfile(IPAddress.Loopback.ToString());
            var client  = new AdministrationClient { ConfigurationUpdateFailure = new IOException(Error) };
            using var session   = CreateSession(profile, client);
            using var viewModel = new ConnectionWindowViewModel(profile, false, session);
            int closed = 0;
            viewModel.CloseRequested += (_, _) => ++closed;
            viewModel.KeepServiceRunningOnExit = true;

            // Act
            await viewModel.AcceptCommand.ExecuteAsync(null);

            var failedStatus = viewModel.StatusText;
            var closeRequestsAfterFailure = closed;
            var configAfterFailure = client.UpdatedServiceConfiguration;

            client.ConfigurationUpdateFailure = null;
            await viewModel.AcceptCommand.ExecuteAsync(null);

            // Assert
            Assert.AreEqual(Error, failedStatus);
            Assert.AreEqual(0, closeRequestsAfterFailure);
            Assert.IsNull(configAfterFailure);
            Assert.IsNotNull(client.UpdatedServiceConfiguration);
            Assert.IsTrue(client.UpdatedServiceConfiguration.KeepServiceRunningOnExit);
            Assert.AreEqual(1, closed);
        }

        /// <summary>
        /// Verifies that a rejected warning save leaves the edited rule visible.
        /// </summary>
        [TestMethod]
        public async Task WarningEditorKeepsRuleWhenTheServiceRejectsSaving()
        {
            // Arrange
            const string Error = "The warning rule was rejected.";
            var client = new AdministrationClient { WarningSaveFailure = new IOException(Error) };
            using var session = CreateSession(CreateProfile(), client);
            var hardware = new HardwareModel
            {
                HardwareID = "cpu",
                Sensors = [new SensorModel { SensorID = "temperature", SensorKind = SensorKind.Temperature, Value = 42 }],
            };
            var root = HardwareTreeNodeViewModel.CreateHardwareNode(hardware, client, TemperatureUnit.Celsius);
            var sensor = root.Children.SelectMany(group => group.Children).Single();
            var editor = new SensorWarningWindowViewModel(session, sensor);
            int closed = 0;
            editor.CloseRequested += (_, _) => ++closed;
            await editor.LoadAsync();

            // Act
            editor.AddRuleCommand.Execute(null);
            await editor.SaveAndCloseAsync();

            // Assert
            Assert.AreEqual(Error, editor.StatusText);
            Assert.IsFalse(editor.IsBusy);
            Assert.HasCount(1, editor.Rules);
            Assert.IsEmpty(client.WarningRules);
            Assert.AreEqual(0, closed);
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a connection profile for dialog tests.
        /// </summary>
        /// <param name="host">The service host assigned to the profile.</param>
        /// <returns>A connection profile with test defaults.</returns>
        private static HardwareMonitorConnectionProfile CreateProfile(string host = "monitor.example.test")
        {
            return new HardwareMonitorConnectionProfile
            {
                Name = "Remote system",
                ConnectionOptions = new HardwareMonitorConnectionOptions
                {
                    Host                = host,
                    AuthenticationToken = new string('a', 64),
                },
                SubscriptionOptions = new HardwareMonitorSubscriptionOptions(),
            };
        }

        /// <summary>
        /// Creates a live session backed by the test administration client.
        /// </summary>
        /// <param name="profile">The connection profile for the test session.</param>
        /// <param name="client">The test hardware-monitoring client.</param>
        /// <returns>A session backed by the supplied client.</returns>
        private static HardwareMonitorSessionViewModel CreateSession(
            HardwareMonitorConnectionProfile profile,
            AdministrationClient client)
        {
            return new HardwareMonitorSessionViewModel(
                profile,
                client,
                new HardwareMonitorSettings(),
                HardwareMonitorSessionKind.Live,
                new RelayCommand<HardwareMonitorSessionViewModel>(_ => { }),
                new AsyncRelayCommand<HardwareMonitorSessionViewModel>(
                    _ => Task.CompletedTask));
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Supplies one successful probe followed by a failing probe.
        /// </summary>
        private sealed class ProbeClientFactory : IHardwareMonitorClientFactory
        {
            #region Properties

            /// <summary>
            /// Gets the number of probe clients requested by the editor.
            /// </summary>
            public int ProbeCount { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public IConfigurableHardwareMonitorClient Create(
                HardwareMonitorConnectionOptions connectionOptions,
                HardwareMonitorSubscriptionOptions subscriptionOptions)
            {
                ++ProbeCount;

                return new AdministrationClient { FailDiscovery = ProbeCount > 1 };
            }

            #endregion
        }

        /// <summary>
        /// Records administration requests made by the connection editor in tests.
        /// </summary>
        internal sealed class AdministrationClient :
            IConfigurableHardwareMonitorClient,
            IHardwareMonitorAdministrationClient,
            IHardwareMonitorCapabilitiesClient,
            IHardwareMonitorSensorWarningClient
        {
            #region Properties

            /// <inheritdoc/>
            public HardwareMonitorProtocolCapabilities Capabilities { get; init; } = new();

            /// <inheritdoc/>
            public HardwareMonitorSnapshot CurrentSnapshot { get; private set; } =
                HardwareMonitorSnapshot.Empty;

            /// <inheritdoc/>
            public HardwareMonitorConnectionOptions ConnectionOptions { get; private set; } =
                new();

            /// <inheritdoc/>
            public HardwareMonitorHardwareOptions HardwareOptions { get; set; } = new();

            /// <inheritdoc/>
            public bool IncludeHiddenSensors { get; set; }

            /// <inheritdoc/>
            public TimeSpan UpdateInterval { get; set; } = TimeSpan.FromSeconds(1);

            /// <inheritdoc/>
            public TimeSpan? RediscoveryInterval { get; set; }

            /// <inheritdoc/>
            public HardwareMonitorAccessRole AccessRole =>
                HardwareMonitorAccessRole.Administrator;

            /// <inheritdoc/>
            public HardwareMonitorPermissions Permissions =>
                HardwareMonitorPermissions.All;

            /// <inheritdoc/>
            public TimeSpan ServiceUpdateInterval { get; private set; } =
                TimeSpan.FromMilliseconds(500);

            /// <inheritdoc/>
            public HardwareCategoryUpdateIntervals HardwareCategoryUpdateIntervals { get; private set; } = new();

            /// <summary>
            /// Gets or sets the service configuration.
            /// </summary>
            public HardwareMonitorServiceConfiguration ServiceConfiguration { get; init; } =
                new()
                {
                    Language              = "en-US",
                    ServiceUpdateInterval = TimeSpan.FromMilliseconds(500),
                };

            /// <summary>
            /// Gets or sets the updated service configuration.
            /// </summary>
            public HardwareMonitorServiceConfiguration UpdatedServiceConfiguration { get; private set; }

            /// <summary>
            /// Gets the credential changes received by the test client.
            /// </summary>
            public IReadOnlyList<HardwareMonitorCredentialUpdate> UpdatedCredentials { get; private set; } =
                Array.Empty<HardwareMonitorCredentialUpdate>();

            /// <summary>
            /// Gets or sets the combined update count.
            /// </summary>
            public int CombinedUpdateCount { get; private set; }

            /// <summary>
            /// Gets or sets the credential update count.
            /// </summary>
            public int CredentialUpdateCount { get; private set; }

            /// <summary>
            /// Gets the number of hardware-discovery requests.
            /// </summary>
            public int DiscoveryCount { get; private set; }

            /// <summary>
            /// Gets whether the discovery request should produce a transport failure.
            /// </summary>
            public bool FailDiscovery { get; init; }

            /// <summary>
            /// Gets the number of hardware-configuration updates.
            /// </summary>
            public int HardwareUpdateCount { get; private set; }

            /// <summary>
            /// Gets the number of service restart requests.
            /// </summary>
            public int RestartRequests { get; private set; }

            /// <summary>
            /// Gets the number of service shutdown requests.
            /// </summary>
            public int ShutdownRequests { get; private set; }

            /// <summary>
            /// Gets the simulated service-control failure, or null for successful requests.
            /// </summary>
            public Exception ServiceControlFailure { get; init; }

            /// <summary>
            /// Gets or sets a simulated failure when saving service configuration.
            /// </summary>
            public Exception ConfigurationUpdateFailure { get; set; }

            /// <summary>
            /// Gets the simulated warning rule save failure, or null for success.
            /// </summary>
            public Exception WarningSaveFailure { get; init; }

            /// <summary>
            /// Gets the rules stored by the test client.
            /// </summary>
            public List<SensorWarningRule> WarningRules { get; } = new();

            /// <summary>
            /// Gets the rule IDs submitted for saving.
            /// </summary>
            public List<string> SavedWarningRuleIDs { get; } = new();

            /// <summary>
            /// Gets the rule IDs submitted for removal.
            /// </summary>
            public List<string> RemovedWarningRuleIDs { get; } = new();

            /// <inheritdoc/>
            public IReadOnlyList<string> ActiveSensorWarningRuleIDs => Array.Empty<string>();

            #endregion

            #region Public

            /// <inheritdoc/>
            public void ApplyConnectionOptions(HardwareMonitorConnectionOptions connectionOptions)
            {
                ConnectionOptions = connectionOptions?.Clone() ?? new();
            }

            /// <inheritdoc/>
            public void Dispose()
            {
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorSnapshot> DiscoverHardwareAsync(CancellationToken cancellationToken)
            {
                ++DiscoveryCount;

                return FailDiscovery
                     ? Task.FromException<HardwareMonitorSnapshot>(new IOException("probe failed"))
                     : Task.FromResult(CurrentSnapshot);
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorServiceConfigurationResult> GetServiceConfigurationAsync(
                CancellationToken cancellationToken)
            {
                return Task.FromResult(
                    new HardwareMonitorServiceConfigurationResult
                    {
                        Configuration = ServiceConfiguration,
                        Credentials =
                        [
                            new HardwareMonitorCredentialInfo
                            {
                                ID      = "local",
                                Name    = "Local",
                                Role    = HardwareMonitorAccessRole.Local,
                                Enabled = true,
                            },
                        ],
                    });
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorReportResult> GetHardwareReportAsync(
                HardwareMonitorReportKind reportKind,
                CancellationToken cancellationToken)
            {
                return GetHardwareReportAsync(new HardwareMonitorReportOptions { ReportKind = reportKind }, cancellationToken);
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorReportResult> GetHardwareReportAsync(
                HardwareMonitorReportOptions options,
                CancellationToken cancellationToken)
            {
                return Task.FromResult(new HardwareMonitorReportResult
                {
                    ReportKind = options.ReportKind,
                    Snapshot   = CurrentSnapshot,
                });
            }

            /// <inheritdoc/>
            public Task<ACPITableSnapshot> GetACPITablesAsync(CancellationToken cancellationToken)
            {
                return Task.FromResult(new ACPITableSnapshot());
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorSnapshot> RefreshHardwareAsync(CancellationToken cancellationToken)
            {
                return Task.FromResult(CurrentSnapshot);
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorCommandResult> RestartServiceAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ++RestartRequests;

                return ServiceControlFailure == null
                    ? Task.FromResult(HardwareMonitorCommandResult.Successful())
                    : Task.FromException<HardwareMonitorCommandResult>(ServiceControlFailure);
            }

            /// <inheritdoc/>
            public Task SetServiceUpdateIntervalAsync(TimeSpan interval, CancellationToken cancellationToken)
            {
                ServiceUpdateInterval = interval;

                return Task.CompletedTask;
            }

            /// <inheritdoc/>
            public Task SetHardwareCategoryUpdateIntervalsAsync(
                HardwareCategoryUpdateIntervals intervals,
                CancellationToken cancellationToken)
            {
                HardwareCategoryUpdateIntervals = intervals?.Clone() ?? new HardwareCategoryUpdateIntervals();

                return Task.CompletedTask;
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorCommandResult> ShutdownServiceAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ++ShutdownRequests;

                return ServiceControlFailure == null
                    ? Task.FromResult(HardwareMonitorCommandResult.Successful())
                    : Task.FromException<HardwareMonitorCommandResult>(ServiceControlFailure);
            }

            /// <inheritdoc/>
            public Task<IReadOnlyList<SensorWarningRule>> GetSensorWarningRulesAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                return Task.FromResult<IReadOnlyList<SensorWarningRule>>(WarningRules.Select(rule => rule.Clone()).ToArray());
            }

            /// <inheritdoc/>
            public Task UpsertSensorWarningRuleAsync(SensorWarningRule rule, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (WarningSaveFailure != null)
                {
                    return Task.FromException(WarningSaveFailure);
                }

                WarningRules.RemoveAll(previous => previous.ID == rule.ID);
                WarningRules.Add(rule.Clone());
                SavedWarningRuleIDs.Add(rule.ID);

                return Task.CompletedTask;
            }

            /// <inheritdoc/>
            public Task RemoveSensorWarningRuleAsync(string ruleID, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                WarningRules.RemoveAll(rule => rule.ID == ruleID);
                RemovedWarningRuleIDs.Add(ruleID);

                return Task.CompletedTask;
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorCommandResult> TrySetAutomaticFanControlAsync(
                string hardwareID,
                string controlID,
                CancellationToken cancellationToken)
            {
                return Task.FromResult(HardwareMonitorCommandResult.Failed(string.Empty));
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorCommandResult> TrySetManualFanDutyPercentAsync(
                string hardwareID,
                string controlID,
                int dutyPercent,
                CancellationToken cancellationToken)
            {
                return Task.FromResult(HardwareMonitorCommandResult.Failed(string.Empty));
            }

            /// <inheritdoc/>
            public Task UpdateCredentialsAsync(
                IReadOnlyList<HardwareMonitorCredentialUpdate> credentials,
                CancellationToken cancellationToken)
            {
                ++CredentialUpdateCount;
                UpdatedCredentials = credentials;

                return Task.CompletedTask;
            }

            /// <inheritdoc/>
            public Task UpdateHardwareMonitoringAsync(
                HardwareMonitorSubscriptionOptions options,
                CancellationToken cancellationToken)
            {
                ++HardwareUpdateCount;

                return Task.CompletedTask;
            }

            /// <inheritdoc/>
            public Task UpdateServiceConfigurationAsync(
                HardwareMonitorServiceConfiguration configuration,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (ConfigurationUpdateFailure != null)
                {
                    return Task.FromException(ConfigurationUpdateFailure);
                }

                UpdatedServiceConfiguration     = configuration;
                ServiceUpdateInterval           = configuration.ServiceUpdateInterval;
                HardwareCategoryUpdateIntervals = configuration.HardwareCategoryUpdateIntervals.Clone();

                return Task.CompletedTask;
            }

            /// <inheritdoc/>
            public Task UpdateServiceConfigurationAndCredentialsAsync(
                HardwareMonitorServiceConfiguration configuration,
                IReadOnlyList<HardwareMonitorCredentialUpdate> credentials,
                CancellationToken cancellationToken)
            {
                ++CombinedUpdateCount;
                UpdatedServiceConfiguration     = configuration;
                ServiceUpdateInterval           = configuration.ServiceUpdateInterval;
                HardwareCategoryUpdateIntervals = configuration.HardwareCategoryUpdateIntervals.Clone();
                UpdatedCredentials              = credentials;

                return Task.CompletedTask;
            }

            #endregion
        }

        #endregion
    }
}
