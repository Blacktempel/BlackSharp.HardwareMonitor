// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.Tests;
using BlackSharp.HardwareMonitor.UI.MockData;
using BlackSharp.HardwareMonitor.UI.Services;
using BlackSharp.HardwareMonitor.UI.Views;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.DataAccess.Sqlite;
using BlackSharp.MVVM.Dialogs;
using BlackSharp.MVVM.Dialogs.Enums;
using BlackSharp.UI.Avalonia.Controls;
using BlackSharp.UI.Avalonia.Markdown.Controls;
using BlackSharp.UI.Avalonia.TreeDataGrid;
using BlackSharp.UI.Avalonia.Windows.Dialogs;
using CommunityToolkit.Mvvm.Input;
using ScottPlot.Avalonia;
using ScottPlot.Plottables;
using System.Text.Json;
using HardwareMonitorCulture = BlackSharp.HardwareMonitor.Localization.Culture;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies compiled MOSAIC window bindings on the offscreen platform.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class MosaicWindowTests
    {
        #region Public

        /// <summary>
        /// Verifies that the update dialog displays release notes. The viewer stays hidden when there are no notes.
        /// </summary>
        [TestMethod]
        public async Task ApplicationUpdateWindowDisplaysReleaseNotesOnlyWhenPresent()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var update = HardwareMonitorDesignData.ApplicationUpdateWindow;
                var view   = new ApplicationUpdateWindow { DataContext = update };

                try
                {
                    view.Show();
                    Dispatcher.UIThread.RunJobs();

                    var releaseNotes = view.FindControl<GitHubMarkdownViewer>("ReleaseNotesViewer");
                    Assert.IsNotNull(releaseNotes);
                    Assert.AreEqual(update.ReleaseNotes, releaseNotes.Text);
                    Assert.AreEqual(
                        new Uri($"https://github.com/{HardwareMonitorUpdateDefaults.RepositoryOwner}/{HardwareMonitorUpdateDefaults.RepositoryName}/"),
                        releaseNotes.BaseUri);
                    Assert.IsTrue(releaseNotes.IsReadOnly);
                    Assert.IsTrue(releaseNotes.IsEffectivelyVisible);

                    // Act
                    view.DataContext = new ApplicationUpdateResult(false, "No release notes.");
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsFalse(releaseNotes.IsEffectivelyVisible);
                    Assert.AreEqual(string.Empty, releaseNotes.Text);
                }
                finally
                {
                    view.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that the modal update prompt returns the chosen action to its caller.
        /// </summary>
        /// <param name="continueUpdate">Whether to confirm the update.</param>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task ApplicationUpdateWindowReturnsTheChosenAction(bool continueUpdate)
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var owner = new Window();
                var view  = new ApplicationUpdateWindow { DataContext = new ApplicationUpdateResult(false, "Update available.") };

                try
                {
                    owner.Show();
                    var decision = view.ShowDialog<bool>(owner);
                    Dispatcher.UIThread.RunJobs();

                    string actionText = continueUpdate ? LanguageResources.ContinueHeader : LanguageResources.CancelHeader;
                    var action = view.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, actionText));
                    Assert.IsFalse(decision.IsCompleted);

                    // Act
                    action.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(decision.IsCompletedSuccessfully);
                    Assert.AreEqual(continueUpdate, decision.Result);
                }
                finally
                {
                    view.Close();
                    owner.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies the owner, default action and result of the full reset confirmation.
        /// </summary>
        /// <param name="accept">Whether to confirm the operation.</param>
        [DataRow(false)]
        [DataRow(true)]
        [TestMethod]
        public async Task FullResetConfirmationIsModalAndDefaultsToDecline(bool accept)
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var owner   = new Window();
                var service = new AvaloniaApplicationRestartService(owner);

                try
                {
                    owner.Show();
                    var confirmation = service.ConfirmFullResetAsync();
                    Dispatcher.UIThread.RunJobs();

                    var dialog = owner.OwnedWindows.OfType<MessageBox>().Single();
                    var action = dialog.DialogButtons.Single(button => button.ButtonType == (accept ? DialogButtonType.Yes : DialogButtonType.No));

                    Assert.IsFalse(confirmation.IsCompleted);
                    Assert.AreSame(owner, dialog.Owner);
                    Assert.AreEqual(DialogButtonType.No, dialog.DialogButtons.Single(button => button.IsDefault).ButtonType);
                    Assert.AreEqual(LanguageResources.FullResetConfirmation, dialog.Message);

                    // Act
                    dialog.DefaultButtonCommand.Execute(action);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(confirmation.IsCompletedSuccessfully);
                    Assert.AreEqual(accept, confirmation.Result);
                    Assert.IsEmpty(owner.OwnedWindows);
                }
                finally
                {
                    owner.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that the export window returns the selected report contents to its caller.
        /// </summary>
        [TestMethod]
        public async Task ExportWindowReturnsTheSelectedReportContents()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var owner = new Window();
                var view  = new ExportWindow();

                try
                {
                    owner.Show();
                    var result = view.ShowDialog<HardwareExportOptions>(owner);
                    Dispatcher.UIThread.RunJobs();

                    var checkBoxes = view.GetVisualDescendants().OfType<CheckBox>().ToArray();

                    var categories = checkBoxes.Where(checkBox => checkBox.DataContext is ExportCategoryViewModel).ToArray();

                    var user       = checkBoxes.Single(checkBox => Equals(checkBox.Content, LanguageResources.ExportUserNameOption));
                    var computer   = checkBoxes.Single(checkBox => Equals(checkBox.Content, LanguageResources.ExportComputerNameOption));
                    var smbios     = checkBoxes.Single(checkBox => Equals(checkBox.Content, LanguageResources.ExportAllSMBIOSTablesOption));
                    var acpi       = checkBoxes.Single(checkBox => Equals(checkBox.Content, LanguageResources.ExportACPITablesOption));

                    var buttons    = view.GetVisualDescendants().OfType<Button>().ToArray();

                    var selectAll  = buttons.Single(button => Equals(button.Content, LanguageResources.SelectAllHeader));
                    var clearAll   = buttons.Single(button => Equals(button.Content, LanguageResources.ClearAllHeader));
                    var export     = buttons.Single(button => Equals(button.Content, LanguageResources.ExportNowHeader));

                    // Assert the initial selection.
                    Assert.HasCount(18, categories);

                    Assert.IsTrue(categories.All(category => category.IsChecked == true));
                    Assert.IsTrue(user.IsChecked == false);
                    Assert.IsTrue(computer.IsChecked == false);
                    Assert.IsTrue(smbios.IsChecked == true);
                    Assert.IsTrue(acpi.IsChecked == true);

                    // Act
                    clearAll.Command.Execute(clearAll.CommandParameter);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(categories.All(category => category.IsChecked == false));
                    Assert.IsFalse(export.IsEffectivelyEnabled);
                    Assert.IsFalse(smbios.IsEffectivelyEnabled);
                    Assert.IsFalse(acpi.IsEffectivelyEnabled);

                    // Act
                    selectAll.Command.Execute(selectAll.CommandParameter);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(categories.All(category => category.IsChecked == true));
                    Assert.IsTrue(export.IsEffectivelyEnabled);
                    Assert.IsTrue(smbios.IsEffectivelyEnabled);
                    Assert.IsTrue(acpi.IsEffectivelyEnabled);

                    // Act
                    user.IsChecked   = true;
                    smbios.IsChecked = false;
                    acpi.IsChecked   = false;
                    Dispatcher.UIThread.RunJobs();
                    export.Command.Execute(export.CommandParameter);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(result.IsCompletedSuccessfully);
                    var options = result.Result;

                    Assert.IsNotNull(options);
                    Assert.AreEqual(HardwareMonitorReportKind.Standard, options.ReportKind);
                    Assert.HasCount(18, options.Categories);

                    Assert.IsTrue(options.IncludeUserName);
                    Assert.IsFalse(options.IncludeComputerName);
                    Assert.IsFalse(options.IncludeACPITables);
                    Assert.IsTrue(options.IncludeHardwareData);
                    Assert.IsTrue(options.IncludeSensorHistory);
                    Assert.IsTrue(options.IncludeScreenshot);
                }
                finally
                {
                    view.Close();
                    owner.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that the hardware grid follows the selected preview session.
        /// </summary>
        [TestMethod]
        public async Task MainWindowUpdatesTheGridWhenTheSelectedSessionChanges()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));

            // Act and assert
            await session.Dispatch(() =>
            {
                // Arrange
                var viewModel = HardwareMonitorDesignData.MainWindow;
                var window = new MainWindow { DataContext = viewModel };

                try
                {
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var grid = window.FindControl<TreeDataGrid>("HardwareDataGrid");
                    var addSystem = window.FindControl<Button>("AddSystemButton");

                    Assert.IsNotNull(grid);
                    Assert.IsNotNull(grid.Source);
                    Assert.IsNotNull(addSystem);
                    Assert.IsTrue(viewModel.Sessions.Count > 1);

                    var initialRows = grid.ItemsSource;
                    var nextSession = viewModel.Sessions.First(item => item != viewModel.SelectedSession);

                    // Act
                    viewModel.SelectedSession = nextSession;
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(addSystem.IsEnabled);
                    Assert.IsNotEmpty(viewModel.Hardware);
                    Assert.AreNotSame(initialRows, grid.ItemsSource);
                    CollectionAssert.AreEqual(viewModel.Hardware.ToArray(), grid.ItemsSource.Cast<object>().ToArray());
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that service-only mode hides connection settings. Saving requires a service configuration.
        /// </summary>
        [TestMethod]
        public async Task ServiceOnlyConnectionEditorDoesNotAllowSavingWithoutAService()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));

            // Act and assert
            await session.Dispatch(() =>
            {
                // Arrange
                var view = new ConnectionWindow(new HardwareMonitorConnectionProfile(), false, null, serviceOnly: true);

                try
                {
                    // Act
                    view.Show();
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    var viewModel = (ConnectionWindowViewModel)view.DataContext;
                    var tabs = (SettingsLayout)view.Content;

                    var connectionTab = tabs.Items.OfType<TabItem>().Single(item => Equals(item.Header, LanguageResources.ConnectionHeader));
                    var hardwareTab   = tabs.Items.OfType<TabItem>().Single(item => Equals(item.Header, LanguageResources.HardwareSelectionHeader));
                    var serverTab     = tabs.Items.OfType<TabItem>().Single(item => Equals(item.Header, LanguageResources.SettingsServerTabHeader));

                    var save = view.GetVisualDescendants().OfType<Button>().Single(button => ReferenceEquals(button.Command, viewModel.AcceptCommand));

                    Assert.IsFalse(connectionTab.IsVisible);
                    Assert.IsTrue(hardwareTab.IsVisible);

                    Assert.AreEqual(viewModel.CanConfigureHardwareSettings, hardwareTab.IsEnabled);
                    Assert.IsTrue(serverTab.IsVisible);

                    Assert.IsFalse(serverTab.IsEnabled);
                    Assert.IsFalse(view.GetVisualDescendants().OfType<Button>().Any(button =>
                        button.IsEffectivelyVisible && ReferenceEquals(button.Command, viewModel.TestConnectionCommand)));

                    Assert.IsFalse(save.IsEffectivelyEnabled);
                }
                finally
                {
                    view.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that settings preserves the selected hardware item when the display order changes.
        /// </summary>
        [TestMethod]
        public async Task HardwareOrderListReflectsReorderingInTheSettingsEditor()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));

            // Act and assert
            await session.Dispatch(() =>
            {
                // Arrange
                var store = new MockHardwareMonitorSettingsStore();
                using var main = new MainWindowViewModel(
                    null,
                    new MockApplicationThemeService(),
                    new MockSettingsDialogService(),
                    new MockHardwareExportService(),
                    new MockApplicationUpdateService(),
                    new HardwareMonitorSettings(),
                    store,
                    store,
                    new HardwareMonitorFontService());

                var viewModel = new SettingsWindowViewModel(main, new MockApplicationRestartService(), new MockSettingsDirectoryService());
                var view      = new SettingsWindow { DataContext = viewModel };

                try
                {
                    view.Show();
                    Dispatcher.UIThread.RunJobs();

                    var items = view.FindControl<ListBox>("HardwareDisplayOrderList");
                    Assert.IsNotNull(items);
                    Assert.IsGreaterThan(1, items.Items.Count);

                    // Act
                    items.SelectedIndex = 1;
                    var selected = viewModel.SelectedHardwareDisplayOrderItem;
                    viewModel.MoveHardwareDisplayOrderUpCommand.Execute(selected);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsNotNull(selected);
                    Assert.AreSame(selected, items.Items[0]);
                    Assert.AreSame(selected, items.SelectedItem);
                    Assert.AreEqual(0, items.SelectedIndex);
                }
                finally
                {
                    view.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that the window settings category edits a draft that is applied only by Save.
        /// </summary>
        /// <param name="saveChanges">Whether to save or cancel the edits.</param>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task OnScreenDisplaySettingsApplyTheDraftOnlyOnSave(bool saveChanges)
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var settings = new HardwareMonitorSettings();
                using var display = new OnScreenDisplayViewModel(new(), settings, new MockHardwareMonitorSettingsStore());
                var view = new OnScreenDisplaySettingsWindow(display);

                try
                {
                    view.Show();
                    Dispatcher.UIThread.RunJobs();

                    var viewModel  = (OnScreenDisplaySettingsWindowViewModel)view.DataContext;
                    var categories = view.GetVisualDescendants().OfType<ListBox>().Single();
                    var topmost    = view.GetVisualDescendants().OfType<CheckBox>().Single(checkBox => Equals(checkBox.Content, LanguageResources.OnScreenDisplayAlwaysOnTop));
                    var wasTopmost = display.AlwaysOnTop;

                    Assert.IsFalse(topmost.IsEffectivelyVisible);

                    // Act
                    categories.SelectedItem = viewModel.Categories.Single(category => category.Value == OnScreenDisplaySettingsCategory.Window);
                    Dispatcher.UIThread.RunJobs();
                    topmost.IsChecked = !wasTopmost;
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(topmost.IsEffectivelyVisible);
                    Assert.AreEqual(wasTopmost, display.AlwaysOnTop);

                    var command = saveChanges ? viewModel.SaveCommand : viewModel.CancelCommand;
                    var action  = view.GetVisualDescendants().OfType<Button>().Single(button => ReferenceEquals(button.Command, command));

                    // Act
                    action.Command.Execute(action.CommandParameter);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsFalse(view.IsVisible);
                    Assert.AreEqual(saveChanges ? !wasTopmost : wasTopmost, display.AlwaysOnTop);
                }
                finally
                {
                    view.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that the overlay shows an offline pin and persists its position on close.
        /// </summary>
        /// <param name="applicationExit">Whether the overlay closes as part of application exit.</param>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task OnScreenDisplayRetainsEnablementOnlyForApplicationExit(bool applicationExit)
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var settings = new HardwareMonitorSettings
                {
                    OnScreenDisplay = new OnScreenDisplaySettings
                    {
                        IsEnabled = true,
                        PositionX = 120,
                        PositionY = 150,
                        Sensors   =
                        [
                            new OnScreenDisplaySensorReference
                            {
                                ConnectionID = "unavailable-device",
                                HardwareID   = "processor",
                                HardwareName = "Sample processor",
                                HardwareKind = HardwareKind.CPU,
                                SensorID     = "temperature",
                                SensorName   = "Sample temperature",
                            },
                        ],
                    },
                };

                using var display = new OnScreenDisplayViewModel(new(), settings, new MockHardwareMonitorSettingsStore());
                var view          = new OnScreenDisplayWindow { DataContext = display };

                try
                {
                    view.Show();
                    Dispatcher.UIThread.RunJobs();

                    Assert.AreEqual(new PixelPoint(120, 150), view.Position);
                    Assert.IsTrue(view.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == "Sample temperature"));
                    Assert.IsTrue(view.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == LanguageResources.OnScreenDisplayUnavailable));

                    var titleBar = view.FindControl<Grid>("TitleBarGrid");

                    Assert.IsNotNull(titleBar);
                    Assert.IsTrue(titleBar.IsVisible);

                    // Act
                    display.HideTitleBar = true;
                    view.Position = new PixelPoint(180, 195);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsFalse(titleBar.IsVisible);

                    // Act
                    if (applicationExit)
                    {
                        view.CloseForApplicationExit();
                    }
                    else
                    {
                        view.Close();
                    }

                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.AreEqual(applicationExit, display.IsEnabled);
                    Assert.AreEqual(180, settings.OnScreenDisplay.PositionX);
                    Assert.AreEqual(195, settings.OnScreenDisplay.PositionY);
                }
                finally
                {
                    view.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that changing a bound warning threshold affects the service only when Save is selected.
        /// </summary>
        /// <param name="saveChanges">Whether to save or cancel the edited rule.</param>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task SensorWarningEditorSavesOnlyTheEditedThreshold(bool saveChanges)
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));

            await session.Dispatch(async () =>
            {
                // Arrange
                var client = new MockHardwareMonitorClient(
                    new HardwareMonitorConnectionOptions(),
                    "Sample computer",
                    "Sample operating system",
                    HardwareMonitorAccessRole.Administrator,
                    includeDesignerPresentation: true);

                using var liveSession = new HardwareMonitorSessionViewModel(
                    new HardwareMonitorConnectionProfile(),
                    client,
                    new HardwareMonitorSettings(),
                    HardwareMonitorSessionKind.Live,
                    new RelayCommand<HardwareMonitorSessionViewModel>(_ => { }),
                    new AsyncRelayCommand<HardwareMonitorSessionViewModel>(_ => Task.CompletedTask));

                await liveSession.StartAsync();

                var sensor = liveSession.Hardware[0].Children.SelectMany(group => group.Children)
                    .First(node => node.SensorID == "temperature");
                var view = new SensorWarningWindow(liveSession, sensor);

                try
                {
                    view.Show();
                    Dispatcher.UIThread.RunJobs();

                    var model = (SensorWarningWindowViewModel)view.DataContext;
                    if (model.LoadCommand.ExecutionTask != null)
                    {
                        await model.LoadCommand.ExecutionTask;
                    }

                    Dispatcher.UIThread.RunJobs();

                    Assert.IsTrue(model.CanEdit);
                    Assert.HasCount(2, model.Rules);

                    var layout = (SettingsLayout)view.Content;
                    Assert.AreSame(model.SaveCommand, layout.SaveButtonCommand);
                    Assert.AreSame(model.CancelCommand, layout.CloseButtonCommand);

                    var tabStrip = layout.GetVisualDescendants().OfType<ItemsPresenter>()
                        .Single(item => ReferenceEquals(item.TemplatedParent, layout) && item.Name == "PART_ItemsPresenter");

                    Assert.IsFalse(tabStrip.IsEffectivelyVisible);

                    var threshold = view.GetVisualDescendants().OfType<NumericUpDown>()
                        .Single(input => input.Value == 75M);
                    var action = saveChanges ? (System.Windows.Input.ICommand)model.SaveCommand : model.CancelCommand;
                    var button = view.GetVisualDescendants().OfType<Button>().Single(item => ReferenceEquals(item.Command, action));

                    // Act
                    threshold.Value = 80M;
                    Dispatcher.UIThread.RunJobs();
                    button.Command.Execute(button.CommandParameter);

                    if (saveChanges)
                    {
                        await model.SaveCommand.ExecutionTask;
                    }

                    Dispatcher.UIThread.RunJobs();
                    var rules = await client.GetSensorWarningRulesAsync(CancellationToken.None);

                    // Assert
                    Assert.IsFalse(view.IsVisible);
                    Assert.AreEqual(saveChanges ? 80D : 75D, rules.Single(rule => rule.Comparison == SensorWarningComparison.Above).Threshold);
                    Assert.AreEqual(30D, rules.Single(rule => rule.Comparison == SensorWarningComparison.Below).Threshold);
                }
                finally
                {
                    view.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that offline startup opens the requested report. Saved live profiles are skipped.
        /// </summary>
        [TestMethod]
        public async Task OfflineDesktopStartupLoadsReportAndDoesNotCreateServiceSettings()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));
            var directory = Directory.CreateTempSubdirectory("mosaic-import-startup-");

            try
            {
                await session.Dispatch(async () =>
                {
                    // Arrange
                    using var culture = new TestCultureScope();

                    var configuration = directory.FullName;
                    var reportPath    = Path.Combine(configuration, "Sample capture.JSON");
                    var data          = new HardwareMonitorDataFile
                    {
                        CaptureID         = Guid.NewGuid().ToString("D"),
                        CapturedUtc       = DateTime.UtcNow,
                        SourceDisplayName = "Imported computer",
                        ReportHash        = new string('a', HardwareMonitorDataFileSerializer.ReportHashHexLength),
                        Snapshot          = new HardwareMonitorSnapshot
                        {
                            Hardware =
                            [
                                new HardwareModel
                                {
                                    HardwareID   = "processor",
                                    HardwareKind = HardwareKind.CPU,
                                    Name         = "Imported processor",
                                },
                            ],
                        },
                    };

                    File.WriteAllBytes(reportPath, HardwareMonitorDataFileSerializer.SerializeToUtf8Bytes(data));

                    var settingsPath = HardwareMonitorConfigurationPaths.GetSettingsPath(configuration);
                    var settingsFile = new HardwareMonitorSettingsFileStore(settingsPath);

                    settingsFile.Save(new HardwareMonitorSettings
                    {
                        FontSize           = -1,
                        ConnectionProfiles =
                        [
                            new HardwareMonitorConnectionProfile
                            {
                                Name      = "Saved live connection",
                                IsEnabled = true,
                            },
                        ],
                    });

                    var app        = (App)Application.Current;
                    var launch     = HardwareMonitorLaunchOptions.Parse(new[] { "--hardware-data", reportPath });
                    var exceptions = new HardwareMonitorExceptionLogWriter(HardwareMonitorConfigurationPaths.GetLogDirectory(configuration));

                    // Act
                    var view  = app.CreateMainWindow(configuration, launch, exceptions, out _);
                    var model = (MainWindowViewModel)view.DataContext;

                    try
                    {
                        view.Show();
                        Dispatcher.UIThread.RunJobs();
                        await model.StartAsync();

                        // Assert
                        var imported = model.Sessions.Single();

                        Assert.IsTrue(imported.IsImported);
                        Assert.AreEqual("Imported computer", imported.DisplayName);
                        Assert.AreEqual("Imported processor", imported.Hardware.Single().Name);
                        Assert.IsFalse(File.Exists(HardwareMonitorConfigurationPaths.GetServiceSettingsPath(configuration)));
                        Assert.AreEqual(HardwareMonitorSettings.DefaultFontSize, settingsFile.TryLoad().FontSize);
                    }
                    finally
                    {
                        view.Close();
                        app.DisposeApplicationServices();
                    }
                }, CancellationToken.None);
            }
            finally
            {
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that invalid import paths are rejected before creating any service settings.
        /// </summary>
        /// <param name="exists">Whether the invalid file exists with the wrong extension.</param>
        [DataRow(false)]
        [DataRow(true)]
        [TestMethod]
        public async Task OfflineDesktopStartupRejectsMissingOrIncorrectlyNamedReports(bool exists)
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));
            var directory = Directory.CreateTempSubdirectory("mosaic-invalid-import-");

            try
            {
                await session.Dispatch(() =>
                {
                    // Arrange
                    using var culture = new TestCultureScope();

                    var path      = Path.Combine(directory.FullName, exists ? "sample.txt" : "missing.json");
                    var arguments = HardwareMonitorLaunchOptions.Parse(["--hardware-data", path]);
                    var log       = new HardwareMonitorExceptionLogWriter(HardwareMonitorConfigurationPaths.GetLogDirectory(directory.FullName));
                    var app       = (App)Application.Current;

                    if (exists)
                    {
                        File.WriteAllText(path, "not a report");
                    }

                    // Act and assert
                    if (exists)
                    {
                        Assert.ThrowsExactly<InvalidDataException>(() => app.CreateMainWindow(directory.FullName, arguments, log, out _));
                    }
                    else
                    {
                        var error = Assert.ThrowsExactly<FileNotFoundException>(() => app.CreateMainWindow(directory.FullName, arguments, log, out _));
                        Assert.AreEqual(path, error.FileName);
                    }

                    // Assert
                    Assert.IsFalse(File.Exists(HardwareMonitorConfigurationPaths.GetServiceSettingsPath(directory.FullName)));
                }, CancellationToken.None);
            }
            finally
            {
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that desktop startup opens the recording as an imported session. No local service settings file is created.
        /// </summary>
        [TestMethod]
        public async Task DesktopOpensARecordedDatabaseAsAnImportedSession()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory("mosaic-history-import-");

            try
            {
                var path     = Path.Combine(directory.FullName, "sample.db");
                var recorded = new SensorHistoryDatabaseMetadata
                {
                    SourceDisplayName     = "Recorded example",
                    SourceOperatingSystem = "Sample system",
                    Snapshot              = new HardwareMonitorSnapshot { TimestampUtc = new DateTime(2026, 2, 17, 12, 0, 0, DateTimeKind.Utc) },
                };

                await SensorHistoryDatabase.ExportAsync(path, recorded, Array.Empty<SensorHistorySeries>(), CancellationToken.None);
                await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));

                await session.Dispatch(async () =>
                {
                    // Arrange
                    using var culture = new TestCultureScope();

                    var app            = (App)Application.Current;
                    var launch         = HardwareMonitorLaunchOptions.Parse(["--sensor-history", path]);
                    var logWriter      = new HardwareMonitorExceptionLogWriter(HardwareMonitorConfigurationPaths.GetLogDirectory(directory.FullName));
                    using var lifetime = new RecordedDesktopLifetime { ShutdownMode = ShutdownMode.OnExplicitShutdown };

                    // Act
                    app.OpenDesktopSession(lifetime, directory.FullName, launch, logWriter, ShutdownMode.OnMainWindowClose);

                    var view     = (MainWindow)lifetime.MainWindow;
                    var model    = (MainWindowViewModel)view.DataContext;
                    var imported = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    try
                    {
                        model.Sessions.CollectionChanged += (_, _) => imported.TrySetResult();
                        view.Show();
                        await imported.Task.WaitAsync(TimeSpan.FromSeconds(5));

                        // Assert
                        var archive = model.Sessions.Single();
                        Assert.IsTrue(archive.IsImported);
                        Assert.AreEqual("Recorded example", archive.DisplayName);
                        Assert.AreEqual(ShutdownMode.OnMainWindowClose, lifetime.ShutdownMode);
                        Assert.IsFalse(File.Exists(HardwareMonitorConfigurationPaths.GetServiceSettingsPath(directory.FullName)));

                        // Act
                        view.Close();
                        lifetime.SignalExit();

                        // Assert
                        Assert.IsTrue(archive.IsDisposed);
                    }
                    finally
                    {
                        view.Close();
                        lifetime.SignalExit();
                    }
                }, CancellationToken.None);
            }
            finally
            {
                await RecordingFixtureDirectory.DeleteAsync(directory);
            }
        }

        /// <summary>
        /// Checks that the tray menu enables only the actions allowed by the service.
        /// A shutdown notification either closes the tray or switches it to offline mode, according to its setting.
        /// </summary>
        /// <param name="closeTray">Whether a service stop should close the tray.</param>
        [DataRow(false)]
        [DataRow(true)]
        [TestMethod]
        public async Task TrayPolicyAndShutdownNotificationUpdateTheNativeMenu(bool closeTray)
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));
            var directory = Directory.CreateTempSubdirectory("mosaic-tray-menu-");

            try
            {
                await session.Dispatch(async () =>
                {
                    // Arrange
                    var config   = HardwareMonitorConfigurationPaths.GetServiceSettingsPath(directory.FullName);
                    var settings = new HardwareMonitorSettingsFileStore(HardwareMonitorConfigurationPaths.GetSettingsPath(directory.FullName));

                    File.WriteAllText(config, "{\"Port\":23457}");
                    settings.Save(new HardwareMonitorSettings
                    {
                        EnableTrayIcon            = true,
                        CloseTrayOnServiceShutdown = closeTray,
                    });

                    var options = HardwareMonitorTrayLaunchOptions.Parse(new[] { "--config", config, "--port", "23456" });
                    var ready   = await CreateStatusPayloadAsync(new TrayReadyProtocolMessage());
                    var stopped = await CreateStatusPayloadAsync(new ServiceStoppingProtocolMessage());
                    var channel = new SimulatedTrayConnection(ready);

                    using var culture  = new TestCultureScope();
                    using var lifetime = new RecordedDesktopLifetime();
                    using var icon     = new TrayIcon();

                    await using var controller = new HardwareMonitorTrayController(lifetime, icon, options, channel,
                        timeProvider: new StationaryTimeProvider());

                    // Act
                    controller.Start();
                    Dispatcher.UIThread.RunJobs();

                    var menu    = icon.Menu.Items.OfType<NativeMenuItem>().ToArray();
                    var start   = menu.Single(item => Equals(item.Header, LanguageResources.StartServiceHeader));
                    var restart = menu.Single(item => Equals(item.Header, LanguageResources.RestartServiceHeader));
                    var stop    = menu.Single(item => Equals(item.Header, LanguageResources.ShutdownServiceHeader));
                    var configItem = menu.Single(item => Equals(item.Header, LanguageResources.SettingsHeader));

                    // Assert
                    Assert.IsTrue(icon.IsVisible);
                    Assert.AreEqual(LanguageResources.TrayServiceOnlineHeader, menu[0].Header);
                    Assert.IsFalse(start.IsEnabled);
                    Assert.IsTrue(restart.IsEnabled);
                    Assert.IsFalse(stop.IsEnabled);
                    Assert.IsFalse(configItem.IsEnabled);
                    Assert.AreEqual(23457, channel.ProbedPort);

                    var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

                    if (closeTray)
                    {
                        ((IControlledApplicationLifetime)lifetime).Exit += (_, _) => completed.TrySetResult();
                    }
                    else
                    {
                        menu[0].PropertyChanged += (_, args) =>
                        {
                            if (args.Property == NativeMenuItem.HeaderProperty && Equals(menu[0].Header, LanguageResources.TrayServiceOfflineHeader))
                            {
                                completed.TrySetResult();
                            }
                        };
                    }

                    // Act
                    channel.ProbeIsUnavailable = !closeTray;
                    channel.Notification.SetResult(stopped);
                    await completed.Task.WaitAsync(TimeSpan.FromSeconds(5));

                    // Assert
                    Assert.IsTrue(icon.IsVisible);
                    Assert.AreEqual(closeTray ? 1 : 0, lifetime.ShutdownCount);
                    Assert.AreEqual(closeTray ? LanguageResources.TrayServiceOnlineHeader : LanguageResources.TrayServiceOfflineHeader, menu[0].Header);
                    Assert.AreEqual(!closeTray, start.IsEnabled);
                    Assert.AreEqual(closeTray, restart.IsEnabled);
                }, CancellationToken.None);
            }
            finally
            {
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that tray disposal waits for the canceled notification read to exit.
        /// </summary>
        [TestMethod]
        public async Task TrayDisposalAwaitsAnInFlightNotificationRead()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));

            var directory = Directory.CreateTempSubdirectory("mosaic-tray-dispose-");
            var timeout   = TimeSpan.FromSeconds(10);

            Task teardown = null;
            bool started  = false;

            try
            {
                await session.Dispatch(async () =>
                {
                    // Arrange
                    var config = HardwareMonitorConfigurationPaths.GetServiceSettingsPath(directory.FullName);

                    var settings = new HardwareMonitorSettingsFileStore(HardwareMonitorConfigurationPaths.GetSettingsPath(directory.FullName));
                    settings.Save(new HardwareMonitorSettings { EnableTrayIcon = true, CloseTrayOnServiceShutdown = true });

                    var options = HardwareMonitorTrayLaunchOptions.Parse(new[] { "--config", config, "--port", "23456" });
                    var ready   = await CreateStatusPayloadAsync(new TrayReadyProtocolMessage());
                    var stopped = await CreateStatusPayloadAsync(new ServiceStoppingProtocolMessage());

                    var read    = new NotificationReadGate();
                    var channel = new SimulatedTrayConnection(ready) { ReadGate = read };
                    var clock   = new StationaryTimeProvider();

                    using var culture    = new TestCultureScope();
                    using var lifetime   = new RecordedDesktopLifetime();
                    using var icon       = new TrayIcon();
                    using var controller = new HardwareMonitorTrayController(lifetime, icon, options, channel, timeProvider: clock);

                    try
                    {
                        started = true;

                        controller.Start();
                        await read.Started.Task.WaitAsync(timeout);

                        Task reentrantDisposal = null;

                        icon.PropertyChanged += (_, args) =>
                        {
                            if (args.Property == TrayIcon.IsVisibleProperty && !icon.IsVisible)
                            {
                                reentrantDisposal = controller.DisposeAsync().AsTask();
                            }
                        };

                        // Act
                        teardown = controller.DisposeAsync().AsTask();
                        await read.Canceled.Task.WaitAsync(timeout);

                        // Assert
                        Assert.AreSame(teardown, reentrantDisposal);
                        Assert.IsFalse(teardown.IsCompleted);

                        // Act
                        read.Release.TrySetResult();
                        await teardown.WaitAsync(timeout);

                        // Assert
                        Assert.IsFalse(icon.IsVisible);
                    }
                    finally
                    {
                        read.Release.TrySetResult();

                        if (teardown?.IsCompleted != true)
                        {
                            // Stop the fixture loops even if the controller does not cancel them.
                            settings.Save(new HardwareMonitorSettings
                            {
                                EnableTrayIcon             = false,
                                CloseTrayOnServiceShutdown = true
                            });

                            channel.Notification.TrySetResult(stopped);
                            clock.TickPollingTimer();

                            teardown ??= controller.DisposeAsync().AsTask();
                            await teardown.WaitAsync(timeout);
                        }
                    }

                    return true;
                }, CancellationToken.None);
            }
            finally
            {
                if (!started || teardown?.IsCompleted == true)
                {
                    directory.Delete(true);
                }
            }
        }

        /// <summary>
        /// Verifies that changes to the endpoint discard its permissions and reconnect using the configured fallback.
        /// </summary>
        [TestMethod]
        public async Task TrayReloadsItsEndpointAndClearsActionsDuringAnOutage()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));
            var directory = Directory.CreateTempSubdirectory("mosaic-tray-probe-");

            try
            {
                await session.Dispatch(async () =>
                {
                    // Arrange
                    var config   = HardwareMonitorConfigurationPaths.GetServiceSettingsPath(directory.FullName);
                    var options  = HardwareMonitorTrayLaunchOptions.Parse(new[] { "--config", config, "--port", "24571" });
                    var ready    = await CreateStatusPayloadAsync(new TrayReadyProtocolMessage());
                    var channel  = new SimulatedTrayConnection(ready, HardwareMonitorServiceInfluencePolicy.All) { WaitForNotification = false };
                    var settings = new HardwareMonitorSettingsFileStore(HardwareMonitorConfigurationPaths.GetSettingsPath(directory.FullName));

                    settings.Save(new HardwareMonitorSettings { EnableTrayIcon = true, Language = "en-US" });
                    File.WriteAllText(config, "{\"Port\":24572}");

                    using var culture    = new TestCultureScope();
                    using var lifetime   = new ClassicDesktopStyleApplicationLifetime();
                    using var icon       = new TrayIcon();
                    using var controller = new HardwareMonitorTrayController(lifetime, icon, options, channel);

                    await controller.RefreshServiceStatusAsync(CancellationToken.None);
                    Dispatcher.UIThread.RunJobs();

                    var menu    = icon.Menu.Items.OfType<NativeMenuItem>().ToArray();
                    var restart = menu.Single(item => Equals(item.Header, LanguageResources.RestartServiceHeader));
                    var start   = menu.Single(item => Equals(item.Header, LanguageResources.StartServiceHeader));

                    Assert.IsTrue(restart.IsEnabled);
                    Assert.AreEqual(24572, channel.ClientPort);
                    Assert.AreEqual(1, channel.ClientCount);

                    // Act
                    settings.Save(new HardwareMonitorSettings { EnableTrayIcon = true, Language = "de-DE" });
                    File.WriteAllText(config, "{\"Port\":\"invalid\"}");
                    channel.ProbeIsUnavailable = true;

                    await controller.RefreshServiceStatusAsync(CancellationToken.None);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.AreEqual(24571, channel.ProbedPort);
                    Assert.AreEqual(1, channel.ClientCount);
                    Assert.IsFalse(restart.IsEnabled);
                    Assert.IsTrue(start.IsEnabled);
                    Assert.AreEqual(LanguageResources.TrayServiceOfflineHeader, menu[0].Header);
                    Assert.AreEqual(LanguageResources.RestartServiceHeader, restart.Header);

                    // Act
                    channel.ProbeIsUnavailable = false;
                    await controller.RefreshServiceStatusAsync(CancellationToken.None);
                    await controller.RefreshServiceStatusAsync(CancellationToken.None);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.AreEqual(24571, channel.ClientPort);
                    Assert.AreEqual(2, channel.ClientCount);
                    Assert.IsTrue(restart.IsEnabled);
                    Assert.IsFalse(start.IsEnabled);
                    Assert.AreEqual(LanguageResources.TrayServiceOnlineHeader, menu[0].Header);
                }, CancellationToken.None);
            }
            finally
            {
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that a new service configuration follows the application language by default.
        /// </summary>
        [TestMethod]
        public async Task MainWindowCompositionDefaultsTheServiceToTheApplicationLanguage()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));
            var directory = Directory.CreateTempSubdirectory("mosaic-live-composition-");

            try
            {
                await session.Dispatch(() =>
                {
                    // Arrange
                    using var culture   = new TestCultureScope();
                    var configuration   = directory.FullName;
                    var systemLanguage  = HardwareMonitorCulture.GetSystemDefaultName();
                    var desktopLanguage = systemLanguage == "de-DE" ? "en-US" : "de-DE";
                    var settingsFile    = new HardwareMonitorSettingsFileStore(HardwareMonitorConfigurationPaths.GetSettingsPath(configuration));
                    var exceptions      = new HardwareMonitorExceptionLogWriter(HardwareMonitorConfigurationPaths.GetLogDirectory(configuration));
                    var app             = (App)Application.Current;

                    settingsFile.Save(new HardwareMonitorSettings
                    {
                        Language           = desktopLanguage,
                        ConnectionProfiles = [],
                    });

                    // Act
                    var view = app.CreateMainWindow(configuration, HardwareMonitorLaunchOptions.Empty, exceptions, out var preferences);

                    try
                    {
                        // Assert
                        var model = (MainWindowViewModel)view.DataContext;
                        using var serviceSettings = JsonDocument.Parse(
                            File.ReadAllText(HardwareMonitorConfigurationPaths.GetServiceSettingsPath(configuration)));

                        Assert.AreEqual(desktopLanguage, preferences.Language);
                        Assert.AreEqual(string.Empty, serviceSettings.RootElement.GetProperty("Language").GetString());
                        Assert.IsEmpty(model.Sessions);
                    }
                    finally
                    {
                        view.Close();
                        app.DisposeApplicationServices();
                    }
                }, CancellationToken.None);
            }
            finally
            {
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that the tray opens the service editor and sends only confirmed commands.
        /// </summary>
        [TestMethod]
        public async Task TrayCommandsUseTheAuthorizedEndpointAndRequireConfirmation()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));
            var directory = Directory.CreateTempSubdirectory("mosaic-tray-actions-");

            try
            {
                await session.Dispatch(async () =>
                {
                    // Arrange
                    var config  = HardwareMonitorConfigurationPaths.GetServiceSettingsPath(directory.FullName);
                    var options = HardwareMonitorTrayLaunchOptions.Parse(new[] { "--config", config, "--port", "24571" });
                    var ready   = await CreateStatusPayloadAsync(new TrayReadyProtocolMessage());
                    var channel = new SimulatedTrayConnection(ready, HardwareMonitorServiceInfluencePolicy.All);
                    var dialogs = new RecordedTrayDialogs();
                    var opened  = new TaskCompletionSource<ConnectionWindow>(TaskCreationOptions.RunContinuationsAsynchronously);

                    using var culture    = new TestCultureScope();
                    using var lifetime   = new ClassicDesktopStyleApplicationLifetime();
                    using var icon       = new TrayIcon();

                    await using var controller = new HardwareMonitorTrayController(lifetime, icon, options, channel,
                        dialogs, dialogs, new StationaryTimeProvider());

                    using var observer   = Window.WindowOpenedEvent.AddClassHandler(typeof(ConnectionWindow), (sender, _) =>
                    {
                        if (sender is ConnectionWindow window)
                        {
                            opened.TrySetResult(window);
                        }
                    });

                    controller.Start();
                    Dispatcher.UIThread.RunJobs();

                    var menu     = icon.Menu.Items.OfType<NativeMenuItem>().ToArray();
                    var settings = menu.Single(item => Equals(item.Header, LanguageResources.SettingsHeader));
                    var restart  = menu.Single(item => Equals(item.Header, LanguageResources.RestartServiceHeader));
                    var stop     = menu.Single(item => Equals(item.Header, LanguageResources.ShutdownServiceHeader));

                    Assert.IsTrue(settings.IsEnabled);
                    Assert.IsTrue(restart.IsEnabled);
                    Assert.IsTrue(stop.IsEnabled);
                    Assert.AreEqual(1, channel.ClientCount);

                    // Act
                    await ((IAsyncRelayCommand)settings.Command).ExecuteAsync(null);
                    var view = await opened.Task.WaitAsync(TimeSpan.FromSeconds(5));

                    // Assert
                    Assert.IsTrue(view.IsVisible);
                    Assert.AreEqual(2, channel.ClientCount);

                    // Act
                    view.Close();
                    await ((IAsyncRelayCommand)restart.Command).ExecuteAsync(null);

                    // Assert
                    Assert.AreEqual(2, channel.ClientCount);

                    // Act
                    dialogs.ConfirmAction = true;
                    await ((IAsyncRelayCommand)restart.Command).ExecuteAsync(null);
                    await ((IAsyncRelayCommand)stop.Command).ExecuteAsync(null);

                    // Assert
                    Assert.AreEqual(4, channel.ClientCount);
                    Assert.AreEqual(3, dialogs.ConfirmationCount);
                    Assert.IsEmpty(dialogs.Errors);
                    Assert.AreEqual(LanguageResources.TrayServiceOfflineHeader, menu[0].Header);
                    Assert.AreEqual(24571, channel.ProbedPort);
                }, CancellationToken.None);
            }
            finally
            {
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that endpoint failures surface in the tray and invalidate controls for failed service commands.
        /// </summary>
        /// <param name="action">The requested tray operation.</param>
        [DataRow("settings")]
        [DataRow("restart")]
        [DataRow("shutdown")]
        [TestMethod]
        public async Task TrayShowsTheErrorWhenTheEndpointFailsDuringAnAction(string action)
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));
            var directory = Directory.CreateTempSubdirectory("mosaic-tray-connection-error-");

            try
            {
                await session.Dispatch(async () =>
                {
                    // Arrange
                    var config  = HardwareMonitorConfigurationPaths.GetServiceSettingsPath(directory.FullName);
                    var options = HardwareMonitorTrayLaunchOptions.Parse(new[] { "--config", config, "--port", "24571" });
                    var ready   = await CreateStatusPayloadAsync(new TrayReadyProtocolMessage());
                    var channel = new SimulatedTrayConnection(ready, HardwareMonitorServiceInfluencePolicy.All) { WaitForNotification = false };
                    var dialogs = new RecordedTrayDialogs { ConfirmAction = true };

                    using var culture    = new TestCultureScope();
                    using var lifetime   = new ClassicDesktopStyleApplicationLifetime();
                    using var icon       = new TrayIcon();
                    using var controller = new HardwareMonitorTrayController(lifetime, icon, options, channel, dialogs, dialogs);

                    await controller.RefreshServiceStatusAsync(CancellationToken.None);
                    Dispatcher.UIThread.RunJobs();

                    var buttonLabel = action switch
                    {
                        "settings" => LanguageResources.SettingsHeader,
                        "restart"  => LanguageResources.RestartServiceHeader,
                        _          => LanguageResources.ShutdownServiceHeader,
                    };
                    var isServiceCommand = action != "settings";
                    var menu             = icon.Menu.Items.OfType<NativeMenuItem>().ToArray();
                    var item             = menu.Single(entry => Equals(entry.Header, buttonLabel));

                    Assert.IsTrue(item.IsEnabled);
                    channel.ClientIsUnavailable = true;

                    // Act
                    await ((IAsyncRelayCommand)item.Command).ExecuteAsync(null);

                    // Assert
                    Assert.AreEqual(isServiceCommand ? 1 : 0, dialogs.ConfirmationCount);
                    StringAssert.Contains(dialogs.Errors.Single(), "Test service client unavailable.");
                    Assert.AreEqual(isServiceCommand ? LanguageResources.TrayServiceOfflineHeader : LanguageResources.TrayServiceOnlineHeader, menu[0].Header);
                    Assert.AreEqual(!isServiceCommand, item.IsEnabled);
                }, CancellationToken.None);
            }
            finally
            {
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Checks that only the selected server's progress changes during an update.
        /// When the job finishes, Close replaces the start and cancel actions.
        /// </summary>
        [TestMethod]
        public async Task RemoteUpdateWindowUpdatesOnlyTheSelectedTarget()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));

            var completed = await session.Dispatch<bool>(async () =>
            {
                // Arrange
                var viewModel = new RemoteUpdateWindowViewModel(
                [
                    new RemoteUpdateTarget("one", "First server", new HardwareMonitorConnectionOptions()),
                    new RemoteUpdateTarget("two", "Second server", new HardwareMonitorConnectionOptions()),
                ], new MockRemoteUpdateClientFactory(), CancellationToken.None);

                var view = new RemoteUpdateWindow { DataContext = viewModel };

                try
                {
                    view.Show();
                    await viewModel.InitializeAsync();
                    Dispatcher.UIThread.RunJobs();

                    var buttons = view.GetVisualDescendants().OfType<Button>().ToArray();
                    var start   = buttons.Single(button => ReferenceEquals(button.Command, viewModel.StartCommand));
                    var cancel  = buttons.Single(button => ReferenceEquals(button.Command, viewModel.CancelCommand));
                    var close   = buttons.Single(button => ReferenceEquals(button.Command, viewModel.CloseCommand));

                    var other = viewModel.Targets[1];
                    var rowSelection = view.GetVisualDescendants().OfType<CheckBox>().Single(checkBox => ReferenceEquals(checkBox.DataContext, other));

                    Assert.IsTrue(rowSelection.IsChecked == true);
                    Assert.IsTrue(cancel.IsEffectivelyVisible);
                    Assert.IsTrue(start.IsEffectivelyEnabled);
                    Assert.IsFalse(close.IsEffectivelyVisible);

                    // Act
                    rowSelection.IsChecked = false;
                    Dispatcher.UIThread.RunJobs();
                    await ((IAsyncRelayCommand)start.Command).ExecuteAsync(start.CommandParameter);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    var progress = view.GetVisualDescendants().OfType<ProgressBar>().ToArray();
                    Assert.AreEqual(100D, progress.Single(bar => ReferenceEquals(bar.DataContext, viewModel.Targets[0])).Value);
                    Assert.AreEqual(0D, progress.Single(bar => ReferenceEquals(bar.DataContext, other)).Value);
                    Assert.IsFalse(start.IsEffectivelyVisible);
                    Assert.IsFalse(cancel.IsEffectivelyVisible);
                    Assert.IsTrue(close.IsEffectivelyVisible);

                    return viewModel.IsCompleted;
                }
                finally
                {
                    view.Close();
                }
            }, CancellationToken.None);

            // Assert
            Assert.IsTrue(completed);
        }

        /// <summary>
        /// Checks that the history chart puts readings with different units on separate axes.
        /// Automatic overview restores the original axis range after keyboard zoom.
        /// </summary>
        [TestMethod]
        public async Task SensorHistoryPlotsSeparateUnitsAndRestoresAutomaticOverview()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var hardware = new HardwareModel
                {
                    HardwareID   = "device",
                    HardwareKind = HardwareKind.CPU,
                    Name         = "Sample device",
                    Sensors      =
                    [
                        new SensorModel
                        {
                            SensorID   = "temperature",
                            Name       = "Temperature",
                            SensorKind = SensorKind.Temperature,
                            Unit       = HardwareMonitorUnits.Celsius,
                            Value      = 20,
                        },
                        new SensorModel
                        {
                            SensorID   = "power",
                            Name       = "Power",
                            SensorKind = SensorKind.Power,
                            Unit       = HardwareMonitorUnits.Watt,
                            Value      = 55,
                        },
                    ],
                };
                var snapshot = new HardwareMonitorSnapshot { Hardware = [hardware] };
                var client   = new MockHardwareMonitorClient(
                    new HardwareMonitorConnectionOptions(),
                    "Sample device",
                    "Sample OS",
                    HardwareMonitorAccessRole.User);

                using var historySession = new HardwareMonitorSessionViewModel(
                    new HardwareMonitorConnectionProfile(),
                    client,
                    new HardwareMonitorSettings(),
                    HardwareMonitorSessionKind.Live,
                    new RelayCommand<HardwareMonitorSessionViewModel>(_ => { }),
                    new AsyncRelayCommand<HardwareMonitorSessionViewModel>(_ => Task.CompletedTask));

                historySession.SensorHistory.AddSnapshot(snapshot);

                var root = HardwareTreeNodeViewModel.CreateHardwareNode(hardware, client, TemperatureUnit.Fahrenheit);
                historySession.Hardware.Add(root);

                var temperature = root.Children.SelectMany(group => group.Children).Single(node => node.SensorID == "temperature");
                var view        = new SensorHistoryWindow(historySession, temperature);

                try
                {
                    var viewModel   = (SensorHistoryWindowViewModel)view.DataContext;
                    var powerSeries = viewModel.AvailableSensors.Single(series => series.Sensor.SensorID == "power");
                    powerSeries.IsSelected = true;

                    view.Show();
                    Dispatcher.UIThread.RunJobs();

                    var chart    = view.FindControl<AvaPlot>("HistoryPlot");
                    var overview = view.FindControl<Button>("AutoOverviewButton");
                    Assert.IsNotNull(chart);
                    Assert.IsNotNull(overview);

                    var temperatureSeries = viewModel.SelectedSensors.Single(series => series.Sensor.SensorID == "temperature");
                    var traces            = chart.Plot.GetPlottables<Scatter>().ToArray();
                    Assert.HasCount(2, traces);

                    var temperatureTrace = traces.Single(trace => trace.LegendText == temperatureSeries.DisplayName);
                    var powerTrace        = traces.Single(trace => trace.LegendText == powerSeries.DisplayName);
                    Assert.AreNotSame(temperatureTrace.Axes.YAxis, powerTrace.Axes.YAxis);
                    Assert.AreEqual(HardwareMonitorUnits.Fahrenheit, temperatureTrace.Axes.YAxis.Label.Text);
                    Assert.AreEqual(HardwareMonitorUnits.Watt, powerTrace.Axes.YAxis.Label.Text);
                    Assert.AreEqual(68, temperatureTrace.GetAxisLimits().Bottom, 0.001);
                    Assert.AreEqual(55, powerTrace.GetAxisLimits().Bottom, 0.001);

                    var original = chart.Plot.Axes.GetLimits();
                    var middle   = original.Left + (original.Right - original.Left) / 2;
                    var span     = TimeSpan.FromMinutes(4).TotalDays;
                    chart.Plot.Axes.SetLimitsX(middle - span / 2, middle + span / 2);

                    Assert.IsTrue(chart.Focus());
                    Assert.IsFalse(overview.IsEnabled);

                    // Act
                    chart.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Add });
                    var zoomed = chart.Plot.Axes.GetLimits();

                    // Assert
                    Assert.AreEqual(span * 0.8, zoomed.Right - zoomed.Left, 1e-8);
                    Assert.AreEqual(middle, (zoomed.Left + zoomed.Right) / 2, 1e-8);
                    Assert.IsTrue(overview.IsEnabled);

                    // Act
                    overview.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

                    // Assert
                    var restored = chart.Plot.Axes.GetLimits();
                    Assert.IsFalse(overview.IsEnabled);
                    Assert.AreEqual(original.Left, restored.Left, 1e-8);
                    Assert.AreEqual(original.Right, restored.Right, 1e-8);
                }
                finally
                {
                    view.Close();
                }
            }, CancellationToken.None);
        }

        #endregion

        #region Private

        /// <summary>
        /// Serializes the supplied tray notifications into a memory buffer.
        /// </summary>
        /// <param name="messages">The frames returned by the simulated service.</param>
        /// <returns>The encoded frames in their original order.</returns>
        private static async Task<byte[]> CreateStatusPayloadAsync(params HardwareMonitorProtocolMessage[] messages)
        {
            using var stream = new MemoryStream();

            // Encode each protocol message as a frame in the reply stream.
            foreach (var message in messages)
            {
                await HardwareMonitorProtocolStream.WriteMessageAsync(stream, message, CancellationToken.None);
            }

            return stream.ToArray();
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Records desktop shutdown requests and supplies an explicit exit event.
        /// </summary>
        private sealed class RecordedDesktopLifetime : ClassicDesktopStyleApplicationLifetime, IControlledApplicationLifetime
        {
            #region Fields

            /// <summary>
            /// Stores the subscribers to the simulated desktop exit event.
            /// </summary>
            private EventHandler<ControlledApplicationLifetimeExitEventArgs> _exit;

            #endregion

            #region Properties

            /// <summary>
            /// Gets the number of requests to shut down the lifetime.
            /// </summary>
            internal int ShutdownCount { get; private set; }

            #endregion

            #region Internal

            /// <summary>
            /// Raises the recorded desktop exit event.
            /// </summary>
            internal void SignalExit()
            {
                var handlers = _exit;
                _exit = null;
                handlers?.Invoke(this, null);
            }

            #endregion

            #region Interface Implementations

            /// <inheritdoc/>
            event EventHandler<ControlledApplicationLifetimeExitEventArgs> IControlledApplicationLifetime.Exit
            {
                add    => _exit += value;
                remove => _exit -= value;
            }

            /// <inheritdoc/>
            void IControlledApplicationLifetime.Shutdown(int exitCode)
            {
                ++ShutdownCount;
                SignalExit();
            }

            #endregion
        }

        /// <summary>
        /// Returns an initial status response and waits for a simulated shutdown notification.
        /// </summary>
        private sealed class SimulatedTrayConnection : HardwareMonitorTrayConnection
        {
            #region Constructor

            /// <summary>
            /// Stores the encoded reply for the initial reachability probe.
            /// </summary>
            /// <param name="ready">An encoded tray-ready frame.</param>
            /// <param name="influencePolicy">The allowed actions reported by the simulated service.</param>
            internal SimulatedTrayConnection(
                byte[] ready, HardwareMonitorServiceInfluencePolicy influencePolicy = HardwareMonitorServiceInfluencePolicy.Restart)
            {
                _ready = ready;
                _influencePolicy = influencePolicy;
            }

            #endregion

            #region Fields

            /// <summary>
            /// Holds the reply for the initial probe.
            /// </summary>
            private readonly byte[] _ready;

            /// <summary>
            /// Counts the status connections attempted by the controller.
            /// </summary>
            private int _attempt;

            /// <summary>
            /// Stores the policy reported by the simulated clients.
            /// </summary>
            private readonly HardwareMonitorServiceInfluencePolicy _influencePolicy;

            #endregion

            #region Properties

            /// <summary>
            /// Gets the signal that supplies the encoded service notification.
            /// </summary>
            internal TaskCompletionSource<byte[]> Notification { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            /// <summary>
            /// Gets the optional signals for the notification read.
            /// </summary>
            internal NotificationReadGate ReadGate { get; init; }

            /// <summary>
            /// Gets the port used by the most recent probe.
            /// </summary>
            internal int ProbedPort { get; private set; }

            /// <summary>
            /// Gets the number of authenticated clients created by the tray.
            /// </summary>
            internal int ClientCount { get; private set; }

            /// <summary>
            /// Gets the port used by the most recently created authenticated client.
            /// </summary>
            internal int ClientPort { get; private set; }

            /// <summary>
            /// Gets or sets whether the second connection reads a scripted notification.
            /// </summary>
            internal bool WaitForNotification { get; set; } = true;

            /// <summary>
            /// Gets or sets whether status connections should fail.
            /// </summary>
            internal bool ProbeIsUnavailable { get; set; }

            /// <summary>
            /// Gets or sets whether opening an authenticated client should fail.
            /// </summary>
            internal bool ClientIsUnavailable { get; set; }

            #endregion

            #region Internal

            /// <inheritdoc/>
            internal override Task<Stream> ConnectStatusAsync(int port, CancellationToken cancellationToken)
            {
                ProbedPort = port;

                if (ProbeIsUnavailable)
                {
                    throw new IOException("Test status endpoint unavailable.");
                }

                var notification = WaitForNotification && Interlocked.Increment(ref _attempt) == 2 ? Notification.Task : null;

                return Task.FromResult<Stream>(new SimulatedStatusStream(_ready, notification, ReadGate));
            }

            /// <inheritdoc/>
            internal override IConfigurableHardwareMonitorClient CreateClient(HardwareMonitorConnectionOptions options)
            {
                if (ClientIsUnavailable)
                {
                    throw new IOException("Test service client unavailable.");
                }

                ++ClientCount;
                ClientPort = options.Port;

                return new MockHardwareMonitorClient(
                    options,
                    "Sample computer",
                    "Sample operating system",
                    HardwareMonitorAccessRole.Administrator,
                    influencePolicy: _influencePolicy);
            }

            #endregion
        }

        /// <summary>
        /// Coordinates the start, cancellation and release of the notification read.
        /// </summary>
        private sealed class NotificationReadGate
        {
            #region Properties

            /// <summary>
            /// Gets the signal that the notification read is pending.
            /// </summary>
            internal TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            /// <summary>
            /// Gets the signal that the read has received cancellation.
            /// </summary>
            internal TaskCompletionSource Canceled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            /// <summary>
            /// Gets the signal that permits the canceled read to finish.
            /// </summary>
            internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            #endregion
        }

        /// <summary>
        /// Records tray prompts and returns the supplied answer.
        /// </summary>
        private sealed class RecordedTrayDialogs : IConfirmationDialogService, IMessageDialogService
        {
            #region Properties

            /// <summary>
            /// Gets or sets whether to approve a requested action.
            /// </summary>
            internal bool ConfirmAction { get; set; }

            /// <summary>
            /// Gets the number of confirmation requests.
            /// </summary>
            internal int ConfirmationCount { get; private set; }

            /// <summary>
            /// Gets the messages submitted to error dialogs.
            /// </summary>
            internal List<string> Errors { get; } = new();

            #endregion

            #region Public

            /// <inheritdoc/>
            public bool Confirm(string title, string message)
            {
                ++ConfirmationCount;

                return ConfirmAction;
            }

            /// <inheritdoc/>
            public void ShowError(string title, string message)
            {
                Errors.Add(message);
            }

            /// <inheritdoc/>
            public void ShowInformation(string title, string message)
            {
                Assert.Fail("Unexpected information dialog.");
            }

            #endregion
        }

        /// <summary>
        /// Supplies an initial tray reply and an optional notification.
        /// </summary>
        private sealed class SimulatedStatusStream : MemoryStream
        {
            #region Constructor

            /// <summary>
            /// Initializes the status reply and the optional notification signal.
            /// </summary>
            /// <param name="payload">The first frame the controller reads.</param>
            /// <param name="notification">The frame to read once the initial reply has been consumed.</param>
            /// <param name="readGate">The optional signals for a canceled notification read.</param>
            internal SimulatedStatusStream(byte[] payload, Task<byte[]> notification, NotificationReadGate readGate)
                : base(payload, false)
            {
                _notification = notification;
                _readGate     = readGate;
            }

            #endregion

            #region Fields

            /// <summary>
            /// Supplies the encoded notification to this connection.
            /// </summary>
            private readonly Task<byte[]> _notification;

            /// <summary>
            /// Stores optional signals for the notification read and its cancellation.
            /// </summary>
            private readonly NotificationReadGate _readGate;

            /// <summary>
            /// Stores the reader for the notification frame.
            /// </summary>
            private MemoryStream _notificationStream;

            #endregion

            #region Public

            /// <inheritdoc/>
            public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var count = Read(buffer.Span);

                if (count != 0 || buffer.IsEmpty || _notification == null)
                {
                    return count;
                }

                if (_notificationStream == null)
                {
                    _readGate?.Started.TrySetResult();

                    try
                    {
                        _notificationStream = new MemoryStream(await _notification.WaitAsync(cancellationToken).ConfigureAwait(false), false);
                    }
                    catch (OperationCanceledException) when (_readGate != null)
                    {
                        _readGate.Canceled.TrySetResult();
                        await _readGate.Release.Task.ConfigureAwait(false);

                        throw;
                    }
                }

                return await _notificationStream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
            }

            /// <inheritdoc/>
            public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
            }

            /// <inheritdoc/>
            public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
            {
                return ValueTask.CompletedTask;
            }

            /// <inheritdoc/>
            public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                return Task.CompletedTask;
            }

            #endregion

            #region Protected

            /// <inheritdoc/>
            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    _notificationStream?.Dispose();
                }

                base.Dispose(disposing);
            }

            #endregion
        }

        /// <summary>
        /// Provides timers whose polling tick is controlled by the fixture.
        /// </summary>
        private sealed class StationaryTimeProvider : TimeProvider
        {
            #region Fields

            /// <summary>
            /// Stores the periodic timer used by the probe loop.
            /// </summary>
            private StationaryTimer _pollingTimer;

            #endregion

            #region Public

            /// <inheritdoc/>
            public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
            {
                var timer = new StationaryTimer(callback, state);

                if (period != Timeout.InfiniteTimeSpan)
                {
                    Volatile.Write(ref _pollingTimer, timer);
                }

                return timer;
            }

            #endregion

            #region Internal

            /// <summary>
            /// Signals one tick to the current polling timer.
            /// </summary>
            internal void TickPollingTimer()
            {
                Volatile.Read(ref _pollingTimer)?.Tick();
            }

            #endregion

            #region Nested Types

            /// <summary>
            /// Invokes its callback on an explicit tick.
            /// </summary>
            private sealed class StationaryTimer : ITimer
            {
                #region Constructor

                /// <summary>
                /// Stores the callback and its state.
                /// </summary>
                /// <param name="callback">The callback to invoke on a tick.</param>
                /// <param name="state">The state passed to the callback.</param>
                internal StationaryTimer(TimerCallback callback, object state)
                {
                    _callback = callback;
                    _state    = state;
                }

                #endregion

                #region Fields

                /// <summary>
                /// Stores the callback for the next explicit tick.
                /// </summary>
                private TimerCallback _callback;

                /// <summary>
                /// Stores the state supplied to the callback.
                /// </summary>
                private readonly object _state;

                #endregion

                #region Public

                /// <inheritdoc/>
                public bool Change(TimeSpan dueTime, TimeSpan period)
                {
                    return true;
                }

                /// <inheritdoc/>
                public void Dispose()
                {
                    Interlocked.Exchange(ref _callback, null);
                }

                /// <inheritdoc/>
                public ValueTask DisposeAsync()
                {
                    Dispose();

                    return ValueTask.CompletedTask;
                }

                #endregion

                #region Internal

                /// <summary>
                /// Invokes the timer callback if it has not been released.
                /// </summary>
                internal void Tick()
                {
                    Volatile.Read(ref _callback)?.Invoke(_state);
                }

                #endregion
            }

            #endregion
        }

        /// <summary>
        /// Loads the MOSAIC application resources on the offscreen renderer.
        /// </summary>
        internal static class ApplicationBuilder
        {
            /// <summary>
            /// Configures MOSAIC with offscreen drawing and no desktop application lifetime.
            /// </summary>
            /// <returns>The configured application builder.</returns>
            public static AppBuilder BuildAvaloniaApp()
            {
                return AppBuilder.Configure<App>()
                    .UseSkia()
                    .WithInterFont()
                    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
            }
        }

        #endregion
    }
}
