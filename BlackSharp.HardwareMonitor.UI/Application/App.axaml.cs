// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using Avalonia.Threading;
using BlackSharp.Core.Globalization;
using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitor.Contracts.Storage;
using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Data;
using BlackSharp.HardwareMonitor.UI.Input;
using BlackSharp.HardwareMonitor.UI.MockData;
using BlackSharp.HardwareMonitor.UI.Services;
using BlackSharp.HardwareMonitor.UI.Views;
using BlackSharp.HardwareMonitoring.Client.Transport;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.DataAccess.Sqlite;
using BlackSharp.UI.Avalonia.Global;
using BlackSharp.UI.Avalonia.Services;
using System.Globalization;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI
{
    /// <summary>
    /// Provides the app implementation used by the hardware monitoring system.
    /// </summary>
    public sealed partial class App : Application
    {
        #region Fields

        /// <summary>
        /// Stores the main window view model state associated with this instance.
        /// </summary>
        private MainWindowViewModel                      _mainWindowViewModel;

        /// <summary>
        /// Stores the service manager state associated with this instance.
        /// </summary>
        private HardwareMonitorLocalServiceManager       _serviceManager;

        /// <summary>
        /// Stores the unhandled exception handler state associated with this instance.
        /// </summary>
        private HardwareMonitorUnhandledExceptionHandler _unhandledExceptionHandler;

        /// <summary>
        /// Stores the donation reminder service state associated with this instance.
        /// </summary>
        private AvaloniaDonationReminderService          _donationReminderService;

        /// <summary>
        /// Stores the tray controller for the companion tray process.
        /// </summary>
        private HardwareMonitorTrayController            _trayController;

        /// <summary>
        /// Tracks the process-wide window-open handler that establishes keyboard focus in new windows.
        /// </summary>
        private IDisposable                              _initialWindowFocusSubscription;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the keyboard shortcuts for this application instance.
        /// </summary>
        internal ClientHotKeys HotKeys { get; } = new();

        #endregion

        #region Public

        /// <inheritdoc/>
        public override void Initialize()
        {
            if (Design.IsDesignMode)
            {
                Global.FontManager = HardwareMonitorDesignData.FontService;

                SetDesignCulture();
            }
            else
            {
                // Supply the runtime font manager for the XAML resources.
                Global.FontManager = new HardwareMonitorFontService();
            }

            AvaloniaXamlLoader.Load(this);
            Resources.MergedDictionaries.Add(new LocalizedTextResources());

            // Read the global font size to initialize the shared style resources.
            _ = GlobalResourceManager.GlobalFontSize;

            if (Design.IsDesignMode)
            {
                RequestedThemeVariant = ThemeVariant.Dark;
            }
        }

        /// <inheritdoc/>
        public override void OnFrameworkInitializationCompleted()
        {
            if (Design.IsDesignMode)
            {
                base.OnFrameworkInitializationCompleted();

                return;
            }

            _initialWindowFocusSubscription = Window.WindowOpenedEvent.AddClassHandler(
                typeof(Window), OnWindowOpenedForInitialFocus);

            if (Client.TrayLaunchOptions != null)
            {
                if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime trayDesktop)
                {
                    trayDesktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                    _trayController = new HardwareMonitorTrayController(
                        trayDesktop,
                        TrayIcon.GetIcons(this)[0],
                        Client.TrayLaunchOptions);

                    trayDesktop.Exit += OnTrayDesktopExit;

                    _trayController.Start();
                }

                base.OnFrameworkInitializationCompleted();

                return;
            }

            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                var shutdownMode = desktop.ShutdownMode;

                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                if (!HardwareMonitorStoragePaths.TryCheckWriteAccess(out var storageError))
                {
                    Culture.SetCurrent(Culture.GetSystemDefaultName());

                    new AvaloniaMessageDialogService().ShowError(
                        LanguageResources.ApplicationDataHeader,
                        LanguageResources.ApplicationDataUnavailableMessage + Environment.NewLine + storageError.Message);

                    base.OnFrameworkInitializationCompleted();
                    Avalonia.Threading.Dispatcher.UIThread.Post(() => desktop.Shutdown(1));

                    return;
                }

                var configurationDirectory = HardwareMonitorStoragePaths.GetConfigurationDirectory();
                var exceptionLogWriter    = new HardwareMonitorExceptionLogWriter(
                    HardwareMonitorConfigurationPaths.GetLogDirectory(configurationDirectory));

                _unhandledExceptionHandler =
                    new HardwareMonitorUnhandledExceptionHandler(desktop, exceptionLogWriter, DisposeApplicationServices);

                _unhandledExceptionHandler.Attach();

                OpenDesktopSession(desktop, configurationDirectory, Client.LaunchOptions, exceptionLogWriter, shutdownMode);
            }

            base.OnFrameworkInitializationCompleted();
        }

        #endregion

        #region Internal

        /// <summary>
        /// Loads the main window and subscribes to the desktop exit event.
        /// </summary>
        /// <param name="desktop">The desktop lifetime that owns the window.</param>
        /// <param name="configurationDirectory">The application configuration and log root.</param>
        /// <param name="launchOptions">The launch mode and optional import file paths.</param>
        /// <param name="exceptionLogWriter">The log writer for application diagnostics.</param>
        /// <param name="shutdownMode">The shutdown mode to restore once the window is created.</param>
        internal void OpenDesktopSession(
            IClassicDesktopStyleApplicationLifetime desktop,
            string configurationDirectory,
            HardwareMonitorLaunchOptions launchOptions,
            HardwareMonitorExceptionLogWriter exceptionLogWriter,
            ShutdownMode shutdownMode)
        {
            var window = CreateMainWindow(configurationDirectory, launchOptions, exceptionLogWriter, out var settings);

            if (!launchOptions.IsOfflineImport)
            {
                ApplyTrayStartup(configurationDirectory, settings);
            }

            desktop.MainWindow   = window;
            desktop.ShutdownMode = shutdownMode;

            desktop.Exit += OnDesktopExit;
        }

        /// <summary>
        /// Loads client preferences and creates the main window with its requested data sources.
        /// </summary>
        /// <param name="configurationDirectory">The directory that stores client settings.</param>
        /// <param name="launchOptions">The launch mode and optional import file paths.</param>
        /// <param name="exceptionLogWriter">The client exception log writer.</param>
        /// <param name="settings">Receives the loaded client preferences.</param>
        /// <returns>The window bound to the initialized view model.</returns>
        internal MainWindow CreateMainWindow(
            string configurationDirectory,
            HardwareMonitorLaunchOptions launchOptions,
            HardwareMonitorExceptionLogWriter exceptionLogWriter,
            out HardwareMonitorSettings settings)
        {
            var settingsFileStore = new HardwareMonitorSettingsFileStore(
                HardwareMonitorConfigurationPaths.GetSettingsPath(configurationDirectory));

            settings = settingsFileStore.LoadOrCreate();

            var  settingsStore   = new FavoriteTrackingSettingsStore(settingsFileStore, settings);
            bool settingsChanged = false;
            var  language        = Culture.Normalize(settings.Language);

            if (!string.Equals(language, settings.Language, StringComparison.Ordinal))
            {
                settings.Language = language;
                settingsChanged   = true;
            }

            Culture.SetCurrent(language);

            // Apply the saved font settings and copy the resolved family back to the settings.
            var fontService = (HardwareMonitorFontService)Global.FontManager;

            if (settings.FontSize <= 0)
            {
                settings.FontSize = HardwareMonitorSettings.DefaultFontSize;
                settingsChanged   = true;
            }

            fontService.GlobalFontSize = settings.FontSize;

            if (!string.IsNullOrWhiteSpace(settings.FontFamily))
            {
                fontService.GlobalFontFamily = settings.FontFamily;
            }

            if (!string.Equals(settings.FontFamily, fontService.GlobalFontFamily, StringComparison.Ordinal))
            {
                settings.FontFamily = fontService.GlobalFontFamily;
                settingsChanged     = true;
            }

            if (settingsChanged)
            {
                settingsStore.Save(settings);
            }

            var importedHardwareDataSources = LoadHardwareDataSources(launchOptions.HardwareDataFilePaths);

            HardwareMonitorLocalServiceManager      serviceManager         = null;
            IHardwareMonitorConnectionOptionsStore  connectionOptionsStore = NullHardwareMonitorConnectionOptionsStore.Instance;
            IConfigurableHardwareMonitorClient      hardwareMonitorClient  = null;
            IHardwareMonitorClientFactory           clientFactory          = null;
            HardwareMonitorConnectionProfile        initialLocalProfile    = null;

            if (!launchOptions.IsOfflineImport)
            {
                // Live startup owns local service configuration. Import-only startup deliberately never constructs
                // this manager because its constructor materializes service settings on disk.
                serviceManager = new HardwareMonitorLocalServiceManager(configurationDirectory);

                _serviceManager        = serviceManager;
                connectionOptionsStore = serviceManager;

                var initialProfile = settings.ConnectionProfiles.FirstOrDefault(profile => profile.IsEnabled);

                hardwareMonitorClient = initialProfile == null
                    ? null
                    : new TcpHardwareMonitorClient(
                        initialProfile.ConnectionOptions,
                        serviceManager,
                        initialProfile.SubscriptionOptions?.Clone() ?? new HardwareMonitorSubscriptionOptions());

                initialLocalProfile = new HardwareMonitorConnectionProfile
                {
                    Name                = LanguageResources.LocalConnectionProfileName,
                    ConnectionOptions   = serviceManager.ConnectionOptions.Clone(),
                    SubscriptionOptions = new HardwareMonitorSubscriptionOptions(),
                };

                clientFactory = new TcpHardwareMonitorClientFactory(serviceManager);
            }

            var themeService              = new AvaloniaThemeService();
            var updateService             = new AvaloniaApplicationUpdateService();
            var remoteUpdateClientFactory = new TcpRemoteUpdateClientFactory();

            var mainWindow = new MainWindow();

            var hardwareTreeExpansionStatePath = launchOptions.IsOfflineImport
                ? null
                : HardwareMonitorConfigurationPaths.GetHardwareTreeStatePath(configurationDirectory);

            var hardwareExportService      = new AvaloniaHardwareExportService         (mainWindow);
            var settingsDialogService      = new AvaloniaSettingsDialogService         (mainWindow, configurationDirectory);
            var donationDialogService      = new AvaloniaDonationDialogService         (mainWindow);
            var sensorHistoryDialogService = new AvaloniaSensorHistoryDialogService    (mainWindow, exceptionLogWriter);
            var sensorWarningDialogService = new AvaloniaSensorWarningDialogService    (mainWindow);
            var osdSettingsDialogService   = new AvaloniaOnScreenDisplaySettingsDialogService(mainWindow);

            var connectionDialogService = launchOptions.IsOfflineImport
                ? null
                : new AvaloniaConnectionDialogService(
                    mainWindow,
                    serviceManager);

            var confirmationDialogService      = new AvaloniaConfirmationDialogService();
            var messageDialogService           = new AvaloniaMessageDialogService();
            var remoteUpdateDialogService      = new AvaloniaRemoteUpdateDialogService(mainWindow, remoteUpdateClientFactory);
            var initialConnectionDialogService = launchOptions.IsOfflineImport
                ? null
                : new AvaloniaInitialConnectionDialogService(mainWindow);

            var updateDialogService = new AvaloniaApplicationUpdateDialogService(mainWindow);

            // Create the main view model with its monitor client, dialog services and tree-state file path.
            _mainWindowViewModel = new MainWindowViewModel(
                hardwareMonitorClient,
                themeService,
                settingsDialogService,
                hardwareExportService,
                updateService,
                settings,
                settingsStore,
                connectionOptionsStore,
                fontService,
                clientFactory,
                connectionDialogService,
                confirmationDialogService,
                remoteUpdateDialogService,
                initialConnectionDialogService,
                initialLocalProfile,
                messageDialogService,
                donationDialogService,
                sensorHistoryDialogService,
                sensorWarningDialogService,
                updateDialogService,
                hardwareTreeExpansionStatePath,
                osdSettingsDialogService);

            var unknownSMBusDialogService = new AvaloniaUnknownSMBusDialogService(mainWindow);

            _mainWindowViewModel.UnknownSMBusCandidatesDetected += async (_, args) =>
            {
                try
                {
                    await unknownSMBusDialogService.ShowAsync(args);
                }
                catch (Exception ex)
                {
                    messageDialogService.ShowError(
                        LanguageResources.UnknownSMBusDialogTitle,
                        ex.Message);
                }
            };

            if (!launchOptions.IsOfflineImport)
            {
                _donationReminderService = new AvaloniaDonationReminderService(
                    settings,
                    settingsStore,
                    exceptionLogWriter,
                    donationDialogService);
            }

            // Add each imported hardware data source to the view model.
            foreach (var importedDataSource in importedHardwareDataSources)
            {
                _mainWindowViewModel.AddImportedHardwareData(
                    importedDataSource.DataFile,
                    importedDataSource.FilePath);
            }

            mainWindow.DataContext = _mainWindowViewModel;

            mainWindow.Opened      += OnMainWindowOpened;

            if (launchOptions.SensorHistoryFilePaths.Count != 0)
            {
                mainWindow.Opened += async (_, _) =>
                    await ImportSensorHistoryDatabasesAsync(mainWindow, launchOptions.SensorHistoryFilePaths);
            }

            return mainWindow;
        }

        /// <summary>
        /// Disposes the main window view model and the local service manager.
        /// </summary>
        internal void DisposeApplicationServices()
        {
            DisposeMainWindowViewModel();

            _serviceManager?.Dispose();

            _serviceManager = null;
        }

        #endregion

        #region Private

        /// <summary>
        /// Applies the saved tray preference and logs registration failures.
        /// </summary>
        /// <param name="configurationDirectory">The client configuration directory.</param>
        /// <param name="settings">The loaded tray preferences.</param>
        private static void ApplyTrayStartup(string configurationDirectory, HardwareMonitorSettings settings)
        {
            try
            {
                new HardwareMonitorTrayStartupService().Apply(settings.EnableTrayIcon, settings.StartTrayAtLogin);
            }
            catch (Exception ex)
            {
                var trayLogger = new Logger(Path.Combine(
                    HardwareMonitorConfigurationPaths.GetLogDirectory(configurationDirectory),
                    Client.TrayLogFileName));

                trayLogger.Log(
                    LogLevel.Error,
                    "Tray startup",
                    "The tray could not be started or registered for this user.",
                    ex);
            }
        }

        /// <summary>
        /// Schedules initial keyboard focus for every application window.
        /// </summary>
        /// <param name="sender">The window that was opened.</param>
        /// <param name="e">The window-open event data.</param>
        private static void OnWindowOpenedForInitialFocus(object sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (sender is not Window window)
            {
                return;
            }

            window.Activated += OnWindowActivatedForInitialFocus;
            window.Closed    += OnWindowClosedForInitialFocus;

            ScheduleInitialWindowFocus(window);
        }

        /// <summary>
        /// Schedules initial keyboard focus for the activated window.
        /// </summary>
        /// <param name="sender">The activated window.</param>
        /// <param name="e">The activation event data.</param>
        private static void OnWindowActivatedForInitialFocus(object sender, EventArgs e)
        {
            if (sender is Window window)
            {
                ScheduleInitialWindowFocus(window);
            }
        }

        /// <summary>
        /// Removes pending initial-focus handlers when a window closes.
        /// </summary>
        /// <param name="sender">The closed window.</param>
        /// <param name="e">The close event data.</param>
        private static void OnWindowClosedForInitialFocus(object sender, EventArgs e)
        {
            if (sender is Window window)
            {
                DetachInitialWindowFocus(window);
            }
        }

        /// <summary>
        /// Focuses the first keyboard-reachable control.
        /// </summary>
        /// <param name="window">The window whose initial focus is pending.</param>
        private static void ScheduleInitialWindowFocus(Window window)
        {
            Dispatcher.UIThread.Post(() =>
            {
                // Non-activating windows such as the OSD must never take focus from the current application.
                if (!window.IsVisible || !window.IsActive)
                {
                    return;
                }

                var focusManager = window.FocusManager;

                if (focusManager.GetFocusedElement() is Visual focused
                 && !ReferenceEquals(focused, window)
                 && TopLevel.GetTopLevel(focused) == window)
                {
                    DetachInitialWindowFocus(window);

                    return;
                }

                if (window is MainWindow mainWindow && mainWindow.FocusInitialNavigationTarget())
                {
                    DetachInitialWindowFocus(window);

                    return;
                }

                var first = focusManager.FindFirstFocusableElement();

                if (first is Visual target
                 && TopLevel.GetTopLevel(target) == window
                 && focusManager.Focus(first, NavigationMethod.Unspecified, KeyModifiers.None))
                {
                    DetachInitialWindowFocus(window);
                }
            }, DispatcherPriority.Background);
        }

        /// <summary>
        /// Stops observing a window.
        /// </summary>
        /// <param name="window">The window no longer needing initial-focus handling.</param>
        private static void DetachInitialWindowFocus(Window window)
        {
            window.Activated -= OnWindowActivatedForInitialFocus;
            window.Closed    -= OnWindowClosedForInitialFocus;
        }

        /// <summary>
        /// Loads and validates the hardware-data JSON files at the supplied paths.
        /// </summary>
        /// <param name="filePaths">The absolute file paths from the command line.</param>
        /// <returns>The validated hardware-data files and their paths.</returns>
        private static IReadOnlyList<ImportedHardwareDataSource> LoadHardwareDataSources(
            IReadOnlyList<string> filePaths)
        {
            var result = new List<ImportedHardwareDataSource>(filePaths.Count);

            // Validate each hardware-data file and add its deserialized document with its path.
            foreach (var filePath in filePaths)
            {
                var file = new FileInfo(filePath);

                if (!file.Exists)
                {
                    throw new FileNotFoundException("The hardware data file does not exist.", filePath);
                }

                if (!string.Equals(file.Extension, ".json", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException("Hardware data files must use the .json extension.");
                }

                if (file.Length > HardwareMonitorDataFileSerializer.MaximumFileSizeBytes)
                {
                    throw new InvalidDataException(
                        $"The hardware data file exceeds the {HardwareMonitorDataFileSerializer.MaximumFileSizeBytes} byte limit.");
                }

                using var stream = file.OpenRead();
                var dataFile = HardwareMonitorDataFileSerializer.Deserialize(stream);

                result.Add(new ImportedHardwareDataSource(file.FullName, dataFile));
            }

            return result;
        }

        /// <summary>
        /// Opens recorded histories asynchronously, adds them to the view model and displays import errors.
        /// </summary>
        /// <param name="window">The window whose close event cancels the import.</param>
        /// <param name="filePaths">The absolute database paths from the command line.</param>
        /// <returns>A task that represents the database import.</returns>
        private async Task ImportSensorHistoryDatabasesAsync(MainWindow window, IReadOnlyList<string> filePaths)
        {
            using var cancellation = new CancellationTokenSource();

            EventHandler onClosed = (_, _) => cancellation.Cancel();
            window.Closed += onClosed;

            try
            {
                // Open each .db file and add its history or display its import error.
                foreach (var filePath in filePaths)
                {
                    try
                    {
                        var file = new FileInfo(filePath);
                        if (!string.Equals(file.Extension, ".db", StringComparison.OrdinalIgnoreCase))
                        {
                            throw new InvalidDataException("Sensor-history files must use the .db extension.");
                        }

                        var database = await SensorHistoryDatabase.OpenAsync(file.FullName, cancellation.Token);
                        cancellation.Token.ThrowIfCancellationRequested();

                        _mainWindowViewModel.AddImportedSensorHistoryDatabase(database);
                    }
                    catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        if (cancellation.IsCancellationRequested)
                        {
                            break;
                        }

                        new AvaloniaMessageDialogService().ShowError(Path.GetFileName(filePath), ex.Message);
                    }
                }
            }
            finally
            {
                window.Closed -= onClosed;
            }
        }

        /// <summary>
        /// Detaches the window-open handler, displays any reset error, and starts the main view model.
        /// </summary>
        /// <param name="sender">The object that raised the event.</param>
        /// <param name="e">The data associated with the event.</param>
        private async void OnMainWindowOpened(object sender, EventArgs e)
        {
            if (sender is MainWindow mainWindow)
            {
                mainWindow.Opened -= OnMainWindowOpened;

                if (!string.IsNullOrWhiteSpace(Client.FullResetError))
                {
                    new AvaloniaMessageDialogService().ShowError(
                        LanguageResources.FullResetHeader,
                        LanguageResources.FullResetFailed + Environment.NewLine + Client.FullResetError);
                }

                /*
                // Display the unknown-SMBus dialog with a synthetic candidate.
                var candidate = new SMBusCandidateModel
                {
                    VendorID   = 0x8086,
                    DeviceID   = 0xFFFF,
                    PCIAddress = 0x00001F03,
                };

                await new AvaloniaUnknownSMBusDialogService(mainWindow).ShowAsync(
                    new BlackSharp.HardwareMonitor.MVVM.Models.UnknownSMBusCandidatesEventArgs(
                        new[] { candidate },
                        "Test CPU",
                        "Test OS",
                        "1.0.0+1234567890abcdef1234567890abcdef12345678",
                        "18f4f4bd419603f95538837003d9d254c26c23765565162247483f65c50303597bc9ce4d289f21d1c2f1f458828e33dc442100331b35e7eb031b5d38ba6460f8"));
                */
            }

            if (_mainWindowViewModel != null)
            {
                await _mainWindowViewModel.StartAsync();
            }

            if (_donationReminderService != null)
            {
                await _donationReminderService.ShowIfDueAsync();
            }
        }

        /// <summary>
        /// Disposes the initial-focus subscription, application services and unhandled-exception handler.
        /// </summary>
        /// <param name="sender">The desktop application lifetime.</param>
        /// <param name="e">The desktop exit event.</param>
        private void OnDesktopExit(object sender, ControlledApplicationLifetimeExitEventArgs e)
        {
            _initialWindowFocusSubscription?.Dispose();
            _initialWindowFocusSubscription = null;

            DisposeApplicationServices();

            _unhandledExceptionHandler?.Dispose();

            _unhandledExceptionHandler = null;
            _donationReminderService   = null;
        }

        /// <summary>
        /// Releases the tray's socket, icon and settings window during desktop shutdown.
        /// </summary>
        /// <param name="sender">The object that raised the event.</param>
        /// <param name="e">The event data.</param>
        private void OnTrayDesktopExit(object sender, ControlledApplicationLifetimeExitEventArgs e)
        {
            _initialWindowFocusSubscription?.Dispose();
            _initialWindowFocusSubscription = null;

            _trayController?.Dispose();
            _trayController = null;
        }

        /// <summary>
        /// Disposes and clears the main window view model.
        /// </summary>
        private void DisposeMainWindowViewModel()
        {
            _mainWindowViewModel?.Dispose();

            _mainWindowViewModel = null;
        }

        /// <summary>
        /// Updates design culture.
        /// </summary>
        private static void SetDesignCulture()
        {
            var designCulture = CultureInfo.GetCultureInfo("en-US");

            CultureUtilities.SetCurrent(designCulture);
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Associates a source file path with a hardware-data document.
        /// </summary>
        private sealed class ImportedHardwareDataSource
        {
            #region Constructor

            /// <summary>
            /// Stores the supplied file path and hardware-data document.
            /// </summary>
            /// <param name="filePath">The source file path.</param>
            /// <param name="dataFile">The parsed hardware-data document.</param>
            public ImportedHardwareDataSource(string filePath, HardwareMonitorDataFile dataFile)
            {
                FilePath = filePath;
                DataFile = dataFile;
            }

            #endregion

            #region Properties

            /// <summary>
            /// Gets the source file path.
            /// </summary>
            public string FilePath { get; }

            /// <summary>
            /// Gets the parsed hardware-data document.
            /// </summary>
            public HardwareMonitorDataFile DataFile { get; }

            #endregion
        }

        #endregion
    }
}
