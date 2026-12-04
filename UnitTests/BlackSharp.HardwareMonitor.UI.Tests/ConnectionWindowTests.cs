// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.MockData;
using BlackSharp.HardwareMonitor.UI.Views;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.UI.Avalonia.Controls;
using CommunityToolkit.Mvvm.Input;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies modal connection editing, security options and authorization in the offscreen connection window.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class ConnectionWindowTests
    {
        #region Public

        /// <summary>
        /// Verifies that a remote connection requires a token and makes the untrusted-certificate warning visible.
        /// </summary>
        [TestMethod]
        public async Task RemoteConnectionRequiresATokenAndReturnsTheEditedTLSProfile()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var profile = CreateProfile("remote.example.invalid");
                var owner   = new Window();
                var view    = new ConnectionWindow(profile, true, null);

                try
                {
                    owner.Show();
                    var result = view.ShowDialog<HardwareMonitorConnectionProfile>(owner);
                    Dispatcher.UIThread.RunJobs();

                    var model = (ConnectionWindowViewModel)view.DataContext;
                    var layout = (SettingsLayout)view.Content;

                    var save  = FindAction(view, LanguageResources.ConnectHeader);

                    // Act
                    Click(view, save);

                    // Assert
                    Assert.IsFalse(result.IsCompleted);
                    Assert.IsTrue(view.GetVisualDescendants().OfType<TextBlock>().Any(text =>
                        text.Text == LanguageResources.ConnectionAuthenticationTokenRequired && text.IsEffectivelyVisible));

                    // Act
                    var panel = layout.GetVisualDescendants().OfType<SettingsCategoryPanel>()
                        .Single(item => ReferenceEquals(item.Categories, model.ConnectionCategories));

                    var categories = FindCategories(view, model.ConnectionCategories);
                    var securityCategory = model.ConnectionCategories.Single(item => item.Value == ConnectionSettingsCategory.Security);

                    var toggle = panel.GetVisualDescendants().OfType<ToggleButton>()
                        .Single(button => button.Name == "PART_CategoryToggle");

                    categories.SelectedItem = securityCategory;
                    Dispatcher.UIThread.RunJobs();
                    Click(view, toggle);

                    var token      = FindControlWithToolTip<TextBox>(view, LanguageResources.ConnectionAuthenticationTokenToolTip);
                    var security   = FindControlWithToolTip<ComboBox>(view, LanguageResources.ConnectionSecurityModeToolTip);
                    var reveal     = FindAction(view, LanguageResources.ConnectionShowTokenHeader);
                    var warning    = view.GetVisualDescendants().OfType<TextBlock>().Single(text =>
                        text.Text == LanguageResources.ConnectionSecurityUntrustedWarning);

                    // Assert
                    Assert.IsFalse(panel.IsCategoryPaneExpanded);
                    Assert.IsFalse(categories.IsEffectivelyVisible);

                    Assert.AreSame(securityCategory, model.SelectedConnectionCategory);
                    Assert.IsTrue(token.IsEffectivelyVisible);

                    Assert.AreSame(model.AcceptCommand, save.Command);
                    Assert.AreSame(model.CancelCommand, layout.CloseButtonCommand);

                    Assert.IsFalse(token.RevealPassword);
                    Assert.IsFalse(warning.IsEffectivelyVisible);

                    // Act
                    token.Text = "fixture-token";
                    security.SelectedItem = model.SecurityModes.Single(item => item.Value == ConnectionSecurityMode.TLSAllowUntrustedCertificate);
                    Click(view, reveal);

                    // Assert
                    Assert.IsTrue(token.RevealPassword);
                    Assert.IsTrue(warning.IsEffectivelyVisible);

                    // Act
                    Click(view, save);

                    // Assert
                    Assert.IsTrue(result.IsCompletedSuccessfully);
                    Assert.AreNotSame(profile, result.Result);
                    Assert.AreEqual(profile.ConnectionOptions.Host, result.Result.ConnectionOptions.Host);
                    Assert.AreEqual("fixture-token", result.Result.ConnectionOptions.AuthenticationToken);
                    Assert.IsTrue(result.Result.ConnectionOptions.UseTLS);
                    Assert.IsTrue(result.Result.ConnectionOptions.AllowUntrustedServerCertificate);
                    Assert.IsFalse(result.Result.ConnectionOptions.UseLocalTransport);
                    Assert.IsTrue(string.IsNullOrEmpty(profile.ConnectionOptions.AuthenticationToken));
                }
                finally
                {
                    view.Close();
                    owner.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that saving a loopback connection uses the configured service port for IPC.
        /// </summary>
        [TestMethod]
        public async Task LoopbackConnectionUsesTheCurrentLocalServicePort()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var profile = CreateProfile("127.0.0.1");
                var current = new HardwareMonitorConnectionOptions { UseLocalTransport = true, Port = 45219 };
                var owner   = new Window();
                var view    = new ConnectionWindow(profile, true, null, localConnectionOptions: current);

                try
                {
                    owner.Show();
                    var result = view.ShowDialog<HardwareMonitorConnectionProfile>(owner);
                    Dispatcher.UIThread.RunJobs();

                    // Act
                    Click(view, FindAction(view, LanguageResources.ConnectHeader));

                    // Assert
                    Assert.IsTrue(result.IsCompletedSuccessfully);
                    Assert.IsTrue(result.Result.ConnectionOptions.UseLocalTransport);
                    Assert.AreEqual(45219, result.Result.ConnectionOptions.Port);
                    Assert.AreEqual(45217, profile.ConnectionOptions.Port);
                }
                finally
                {
                    view.Close();
                    owner.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies the client's destination port and the service's listening port stay independent during editing.
        /// </summary>
        [TestMethod]
        public async Task AuthorizedServiceAndClientPortsRemainSeparateEdits()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var profile = CreateProfile("remote.example.invalid", "fixture-token");
                var client  = new MockHardwareMonitorClient(
                    new HardwareMonitorConnectionOptions { Host = "192.0.2.12", Port = 45220 },
                    "Example workstation",
                    "Example OS",
                    HardwareMonitorAccessRole.Administrator);
                using var live = CreateLiveSession(profile, client);
                var owner      = new Window();
                var view       = new ConnectionWindow(profile, false, live);

                try
                {
                    owner.Show();
                    var result = view.ShowDialog<HardwareMonitorConnectionProfile>(owner);
                    Dispatcher.UIThread.RunJobs();

                    var model = (ConnectionWindowViewModel)view.DataContext;

                    // Act
                    SelectTab(view, LanguageResources.SettingsServerTabHeader);
                    var categories = FindCategories(view, model.ServerCategories);
                    categories.SelectedItem = model.ServerCategories.Single(item => item.Value == ServerSettingsCategory.Network);
                    Dispatcher.UIThread.RunJobs();
                    var listenPort = FindControlWithToolTip<NumericUpDown>(view, LanguageResources.ServicePortToolTip);

                    // Assert
                    Assert.IsTrue(listenPort.IsEffectivelyEnabled);
                    Assert.AreEqual(45220m, listenPort.Value);

                    // Act
                    listenPort.Value = 45221m;
                    SelectTab(view, LanguageResources.ConnectionHeader);
                    var clientPort = FindControlWithToolTip<NumericUpDown>(view, LanguageResources.ConnectionPortToolTip);

                    // Assert
                    Assert.AreEqual(45217m, clientPort.Value);
                    Assert.AreEqual(45221m, model.ServicePort);

                    // Act
                    Click(view, FindAction(view, LanguageResources.CancelHeader));

                    // Assert
                    Assert.IsTrue(result.IsCompletedSuccessfully);
                    Assert.IsNull(result.Result);
                    Assert.AreEqual(45217, live.Profile.ConnectionOptions.Port);
                    Assert.AreEqual(45220, client.ConnectionOptions.Port);
                }
                finally
                {
                    view.Close();
                    owner.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies hardware selection and service editors reflect the connected user's permissions.
        /// </summary>
        /// <param name="role">The authenticated role applied by the simulated service.</param>
        /// <param name="canEditService">Whether the role may edit service settings.</param>
        [TestMethod]
        [DataRow(HardwareMonitorAccessRole.Administrator, true)]
        [DataRow(HardwareMonitorAccessRole.User, false)]
        public async Task ConnectionTabsReflectTheUsersServicePermissions(HardwareMonitorAccessRole role, bool canEditService)
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var profile = CreateProfile("remote.example.invalid", "fixture-token");
                var client  = new MockHardwareMonitorClient(profile.ConnectionOptions, "Example workstation", "Example OS", role);
                using var live = CreateLiveSession(profile, client);
                var view = new ConnectionWindow(profile, false, live);

                try
                {
                    view.Show();
                    Dispatcher.UIThread.RunJobs();
                    var model = (ConnectionWindowViewModel)view.DataContext;
                    var tabs  = view.GetVisualDescendants().OfType<TabControl>().Single();

                    // Act
                    SelectTab(view, LanguageResources.SettingsServerTabHeader);

                    // Assert
                    var language = FindControlWithToolTip<ComboBox>(view, LanguageResources.ServiceLanguageToolTip);
                    var interval = FindControlWithToolTip<NumericUpDown>(view, LanguageResources.ServiceUpdateIntervalToolTip);
                    var priority = FindControlWithToolTip<ComboBox>(view, LanguageResources.ServiceStartupPriorityToolTip);

                    Assert.AreEqual(canEditService, language.IsEffectivelyEnabled);
                    Assert.AreEqual(canEditService, interval.IsEffectivelyEnabled);
                    Assert.AreEqual(canEditService, priority.IsEffectivelyEnabled);
                    Assert.AreEqual(canEditService, FindTab(tabs, LanguageResources.HardwareSelectionHeader).IsEffectivelyEnabled);

                    var categories = FindCategories(view, model.ServerCategories);
                    var credentials = model.ServerCategories.Single(item => item.Value == ServerSettingsCategory.Credentials);
                    var entry = categories.ContainerFromItem(credentials);
                    Assert.IsNotNull(entry);
                    Assert.AreEqual(canEditService, entry.IsEffectivelyEnabled);

                    if (canEditService)
                    {
                        // Act
                        SelectTab(view, LanguageResources.HardwareSelectionHeader);
                        var cpu = model.HardwareCategorySettings.Single(item => item.HardwareKind == HardwareKind.CPU);

                        var defaultInterval = FindControlWithToolTip<CheckBox>(
                            view, LanguageResources.UseDefaultUpdateIntervalToolTip, cpu.Polling);

                        var value = FindControlWithToolTip<NumericUpDown>(
                            view, LanguageResources.HardwareCategoryUpdateIntervalToolTip, cpu.Polling);

                        // Assert
                        Assert.IsFalse(value.IsEffectivelyEnabled);

                        // Act
                        defaultInterval.IsChecked = false;
                        Dispatcher.UIThread.RunJobs();

                        // Assert
                        Assert.IsTrue(value.IsEffectivelyEnabled);
                    }
                }
                finally
                {
                    view.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that the service-only dialog selects Normal by default. It saves the chosen autostart priority.
        /// </summary>
        [TestMethod]
        public async Task ServiceOnlyDialogSavesSelectedAutostartPriority()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(async () =>
            {
                // Arrange
                var profile = CreateProfile("remote.example.invalid", "fixture-token");
                var client  = new MockHardwareMonitorClient(
                    profile.ConnectionOptions, "Example workstation", "Example OS", HardwareMonitorAccessRole.Administrator);

                using var live = CreateLiveSession(profile, client);
                var owner      = new Window();
                var view       = new ConnectionWindow(profile, false, live, serviceOnly: true);

                try
                {
                    owner.Show();
                    var result = view.ShowDialog<HardwareMonitorConnectionProfile>(owner);
                    Dispatcher.UIThread.RunJobs();

                    var model    = (ConnectionWindowViewModel)view.DataContext;
                    var priority = FindControlWithToolTip<ComboBox>(view, LanguageResources.ServiceStartupPriorityToolTip);
                    var selected = model.SelectedServiceStartupPriority;
                    var options  = model.ServiceStartupPriorities.Select(item => item.DisplayName).ToArray();

                    // Act
                    priority.SelectedItem = model.ServiceStartupPriorities.Single(
                        item => item.Value == HardwareMonitorServiceStartupPriority.High);

                    Click(view, FindAction(view, LanguageResources.SettingsSaveHeader));

                    var saved = await client.GetServiceConfigurationAsync(CancellationToken.None);

                    // Assert
                    CollectionAssert.AreEqual(
                        new[]
                        {
                            LanguageResources.ServiceStartupPriorityLow,
                            LanguageResources.ServiceStartupPriorityNormal,
                            LanguageResources.ServiceStartupPriorityHigh,
                        },
                        options);

                    Assert.AreEqual(HardwareMonitorServiceStartupPriority.Normal, selected.Value);
                    Assert.IsTrue(result.IsCompletedSuccessfully);
                    Assert.AreEqual(HardwareMonitorServiceStartupPriority.High, saved.Configuration.ServiceStartupPriority);
                }
                finally
                {
                    view.Close();
                    owner.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies the authorized service-only dialog validates new credentials and saves them with a changed service interval.
        /// </summary>
        [TestMethod]
        public async Task ServiceOnlyDialogRequiresAValidCredentialBeforeSavingChanges()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(async () =>
            {
                // Arrange
                var profile = CreateProfile("remote.example.invalid", "fixture-token");
                var client  = new MockHardwareMonitorClient(
                    profile.ConnectionOptions, "Example workstation", "Example OS", HardwareMonitorAccessRole.Administrator);
                using var live = CreateLiveSession(profile, client);
                var owner      = new Window();
                var view       = new ConnectionWindow(profile, false, live, serviceOnly: true);

                try
                {
                    owner.Show();
                    var result = view.ShowDialog<HardwareMonitorConnectionProfile>(owner);
                    Dispatcher.UIThread.RunJobs();

                    var model = (ConnectionWindowViewModel)view.DataContext;
                    var tabs  = view.GetVisualDescendants().OfType<TabControl>().Single();
                    Assert.IsFalse(FindTab(tabs, LanguageResources.ConnectionHeader).IsVisible);
                    Assert.AreSame(FindTab(tabs, LanguageResources.SettingsServerTabHeader), tabs.SelectedItem);
                    var baseline = await client.GetServiceConfigurationAsync(CancellationToken.None);

                    // Act
                    var interval = FindControlWithToolTip<NumericUpDown>(view, LanguageResources.ServiceUpdateIntervalToolTip);
                    interval.Value = 3500m;
                    var categories = FindCategories(view, model.ServerCategories);
                    categories.SelectedItem = model.ServerCategories.Single(item => item.Value == ServerSettingsCategory.Credentials);
                    Dispatcher.UIThread.RunJobs();
                    Click(view, FindAction(view, LanguageResources.AddCredentialHeader));

                    // Assert
                    var credential = model.ServiceCredentials.Single(item => item.IsNew);
                    var identifier = FindControlWithToolTip<TextBox>(view, LanguageResources.CredentialIDToolTip, credential);
                    var token      = FindControlWithToolTip<TextBox>(view, LanguageResources.CredentialTokenToolTip, credential);
                    var existing   = model.ServiceCredentials.First(item => !item.IsNew);
                    Assert.IsTrue(identifier.IsEffectivelyEnabled);
                    Assert.IsFalse(FindControlWithToolTip<TextBox>(view, LanguageResources.CredentialIDToolTip, existing).IsEffectivelyEnabled);
                    Assert.IsFalse(string.IsNullOrEmpty(identifier.Text));
                    Assert.IsGreaterThanOrEqualTo(32, token.Text.Length);

                    // Act
                    identifier.Text = "fixture-operator";
                    FindControlWithToolTip<TextBox>(view, LanguageResources.CredentialNameToolTip, credential).Text = "Fixture operator";
                    token.Text = "too short";
                    var save = FindAction(view, LanguageResources.SettingsSaveHeader);
                    Click(view, save);

                    // Assert
                    Assert.IsFalse(result.IsCompleted);
                    Assert.AreEqual(LanguageResources.CredentialTokenInvalid, model.StatusText);
                    var unchanged = await client.GetServiceConfigurationAsync(CancellationToken.None);
                    CollectionAssert.AreEquivalent(
                        baseline.Credentials.Select(item => item.ID).ToArray(),
                        unchanged.Credentials.Select(item => item.ID).ToArray());
                    Assert.AreEqual(baseline.Configuration.ServiceUpdateInterval, unchanged.Configuration.ServiceUpdateInterval);

                    // Act
                    token.Text = new string('x', 32);
                    Click(view, save);

                    // Assert
                    Assert.IsTrue(result.IsCompletedSuccessfully);
                    Assert.IsNull(result.Result);
                    var configuration = await client.GetServiceConfigurationAsync(CancellationToken.None);
                    var saved = configuration.Credentials.Single(item => item.ID == "fixture-operator");
                    Assert.HasCount(baseline.Credentials.Count + 1, configuration.Credentials);
                    Assert.AreEqual("Fixture operator", saved.Name);
                    Assert.AreEqual(HardwareMonitorAccessRole.User, saved.Role);
                    Assert.IsFalse(credential.IsNew);
                    Assert.AreEqual(TimeSpan.FromMilliseconds(3500), configuration.Configuration.ServiceUpdateInterval);
                }
                finally
                {
                    view.Close();
                    owner.Close();
                }

                return true;
            }, CancellationToken.None);
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates the connection profile used by one dialog.
        /// </summary>
        /// <param name="host">The connection's host.</param>
        /// <param name="token">The optional authentication token.</param>
        /// <returns>The editable profile.</returns>
        private static HardwareMonitorConnectionProfile CreateProfile(string host, string token = null)
        {
            return new HardwareMonitorConnectionProfile
            {
                ID   = "test-profile",
                Name = "Example system",
                ConnectionOptions = new HardwareMonitorConnectionOptions
                {
                    Host                = host,
                    Port                = 45217,
                    AuthenticationToken = token,
                },
            };
        }

        /// <summary>
        /// Creates a live-session model backed by the supplied simulated client.
        /// </summary>
        /// <param name="profile">The session's client-side connection profile.</param>
        /// <param name="client">The simulated monitoring service.</param>
        /// <returns>The session supplied to the connection editor.</returns>
        private static HardwareMonitorSessionViewModel CreateLiveSession(
            HardwareMonitorConnectionProfile profile, MockHardwareMonitorClient client)
        {
            return new HardwareMonitorSessionViewModel(
                profile,
                client,
                new HardwareMonitorSettings(),
                HardwareMonitorSessionKind.Live,
                new RelayCommand<HardwareMonitorSessionViewModel>(_ => { }),
                new AsyncRelayCommand<HardwareMonitorSessionViewModel>(_ => Task.CompletedTask));
        }

        /// <summary>
        /// Finds the setting input with the specified tooltip.
        /// </summary>
        /// <typeparam name="T">The input control type.</typeparam>
        /// <param name="view">The window containing the input.</param>
        /// <param name="tooltip">The tooltip associated with the setting.</param>
        /// <param name="dataContext">The optional editor row that owns the input.</param>
        /// <returns>The matched input.</returns>
        private static T FindControlWithToolTip<T>(Window view, string tooltip, object dataContext = null) where T : Control
        {
            return view.GetVisualDescendants().OfType<T>().Single(control =>
                Equals(ToolTip.GetTip(control), tooltip)
                && (dataContext == null || ReferenceEquals(control.DataContext, dataContext)));
        }

        /// <summary>
        /// Finds the category list bound to the specified source.
        /// </summary>
        /// <param name="view">The connection window.</param>
        /// <param name="source">The category collection for the selected tab.</param>
        /// <returns>The list bound to that source.</returns>
        private static ListBox FindCategories(Window view, object source)
        {
            return view.GetVisualDescendants().OfType<ListBox>().Single(list => ReferenceEquals(list.ItemsSource, source));
        }

        /// <summary>
        /// Finds an editor action by its localized label.
        /// </summary>
        /// <param name="view">The connection window.</param>
        /// <param name="label">The button label.</param>
        /// <returns>The matched action button.</returns>
        private static Button FindAction(Window view, string label)
        {
            return view.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, label));
        }

        /// <summary>
        /// Finds the settings tab with the requested label.
        /// </summary>
        /// <param name="tabs">The settings tab control.</param>
        /// <param name="header">The tab header text.</param>
        /// <returns>The matching tab.</returns>
        private static TabItem FindTab(TabControl tabs, string header)
        {
            return tabs.Items.OfType<TabItem>().Single(tab => Equals(tab.Header, header));
        }

        /// <summary>
        /// Selects a settings tab and processes the resulting layout work.
        /// </summary>
        /// <param name="view">The connection window.</param>
        /// <param name="header">The tab to select.</param>
        private static void SelectTab(Window view, string header)
        {
            var tabs = view.GetVisualDescendants().OfType<TabControl>().Single();
            tabs.SelectedItem = FindTab(tabs, header);
            Dispatcher.UIThread.RunJobs();
        }

        /// <summary>
        /// Clicks a realized action using the headless pointer.
        /// </summary>
        /// <param name="view">The window receiving the simulated input.</param>
        /// <param name="button">The action to click.</param>
        private static void Click(Window view, Button button)
        {
            var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), view);
            Assert.IsNotNull(point);
            view.MouseDown(point.Value, MouseButton.Left, RawInputModifiers.None);
            view.MouseUp(point.Value, MouseButton.Left, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
        }

        #endregion
    }
}
