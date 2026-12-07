// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.MVVM.Events;
using BlackSharp.MVVM.Theming;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.ViewModels
{
    /// <summary>
    /// Verifies application settings editing and validation.
    /// </summary>
    [TestClass]
    public sealed class SettingsWindowViewModelTests
    {
        #region Public

        /// <summary>
        /// Verifies that the settings folder command reports whether the file manager opened.
        /// </summary>
        [TestMethod]
        public void SettingsDirectoryCommandReportsLaunchResult()
        {
            // Arrange
            var services         = new SettingsWindowTestServices();
            var directoryService = new TestSettingsDirectoryService();

            using var mainWindow = CreateMainWindow(services);

            var viewModel = new SettingsWindowViewModel(mainWindow, services, directoryService);

            // Act
            directoryService.Result = false;
            viewModel.OpenSettingsDirectoryCommand.Execute(null);

            // Assert
            Assert.AreEqual(1, directoryService.OpenCount);

            Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.StatusText));

            // Act
            directoryService.Result = true;
            viewModel.OpenSettingsDirectoryCommand.Execute(null);

            // Assert
            Assert.AreEqual(2, directoryService.OpenCount);
            Assert.AreEqual(string.Empty, viewModel.StatusText);
        }

        /// <summary>
        /// Verifies that confirmation starts a full reset and launch failures are reported.
        /// </summary>
        [TestMethod]
        public async Task FullResetRequiresConfirmation()
        {
            // Arrange
            var services = new SettingsWindowTestServices();

            using var mainWindow = CreateMainWindow(services);

            var viewModel = new SettingsWindowViewModel(
                mainWindow,
                services,
                new TestSettingsDirectoryService());

            viewModel.SelectedGeneralSettingsCategory = viewModel.GeneralSettingsCategories.Single(
                item => item.Value == GeneralSettingsCategory.ApplicationData);

            // Act
            await viewModel.FullResetCommand.ExecuteAsync(null);

            // Assert
            Assert.IsTrue(viewModel.IsApplicationDataCategorySelected);

            Assert.AreEqual(1, services.FullResetConfirmationCount);
            Assert.AreEqual(0, services.FullResetRestartCount);

            // Act
            services.ConfirmFullResetResult       = true;
            services.TryRestartForFullResetResult = false;

            await viewModel.FullResetCommand.ExecuteAsync(null);

            // Assert
            Assert.AreEqual(2, services.FullResetConfirmationCount);
            Assert.AreEqual(1, services.FullResetRestartCount);

            Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.StatusText));

            // Act
            services.TryRestartForFullResetResult = true;

            await viewModel.FullResetCommand.ExecuteAsync(null);

            // Assert
            Assert.AreEqual(3, services.FullResetConfirmationCount);
            Assert.AreEqual(2, services.FullResetRestartCount);
        }

        /// <summary>
        /// Verifies that repeated reset requests keep a single confirmation dialog open.
        /// </summary>
        [TestMethod]
        public async Task FullResetConfirmationPreventsConcurrentRequests()
        {
            // Arrange
            var confirmation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            var services = new SettingsWindowTestServices
            {
                PendingFullResetConfirmation = confirmation.Task,
            };

            using var mainWindow = CreateMainWindow(services);

            var viewModel = new SettingsWindowViewModel(
                mainWindow,
                services,
                new TestSettingsDirectoryService());

            // Act
            var commandTask = viewModel.FullResetCommand.ExecuteAsync(null);
            viewModel.FullResetCommand.Execute(null);

            // Assert
            Assert.IsFalse(viewModel.FullResetCommand.CanExecute(null));

            Assert.AreEqual(1, services.FullResetConfirmationCount);
            Assert.AreEqual(0, services.FullResetRestartCount);

            // Act
            confirmation.SetResult(false);

            await commandTask;

            // Assert
            Assert.IsTrue(viewModel.FullResetCommand.CanExecute(null));

            Assert.AreEqual(0, services.FullResetRestartCount);
        }

        /// <summary>
        /// Verifies persistence and application of the current user's tray preferences.
        /// </summary>
        /// <returns>A task that completes when the preferences have been applied.</returns>
        [TestMethod]
        public async Task TrayPreferencesApplyAndRevertAsync()
        {
            // Arrange
            var services = new SettingsWindowTestServices();
            var tray     = new TestTrayStartupService();

            using var mainWindow = CreateMainWindow(services);

            var viewModel = new SettingsWindowViewModel(mainWindow, services, new TestSettingsDirectoryService(), tray);

            viewModel.SelectedGeneralSettingsCategory = viewModel.GeneralSettingsCategories.Single(
                item => item.Value == GeneralSettingsCategory.Tray);

            // Act
            viewModel.EnableTrayIcon             = false;
            viewModel.CloseTrayOnServiceShutdown = false;
            viewModel.StartTrayAtLogin           = true;

            await viewModel.ApplySettingsCommand.ExecuteAsync(null);

            // Assert
            Assert.IsTrue(viewModel.IsTrayCategorySelected);
            Assert.IsFalse(mainWindow.EnableTrayIcon);
            Assert.IsFalse(mainWindow.CloseTrayOnServiceShutdown);
            Assert.IsTrue(mainWindow.StartTrayAtLogin);

            Assert.AreEqual(1, tray.ApplyCount);

            Assert.IsFalse(tray.Enabled);
            Assert.IsTrue(tray.StartAtLogin);

            // Act
            viewModel.EnableTrayIcon             = true;
            viewModel.CloseTrayOnServiceShutdown = true;
            viewModel.StartTrayAtLogin           = false;

            viewModel.RevertSettingsCommand.Execute(null);

            // Assert
            Assert.IsFalse(viewModel.EnableTrayIcon);
            Assert.IsFalse(viewModel.CloseTrayOnServiceShutdown);
            Assert.IsTrue(viewModel.StartTrayAtLogin);
        }

        /// <summary>
        /// Verifies that seasonal preferences are applied and restored.
        /// </summary>
        [TestMethod]
        public async Task SeasonalPreferencesApplyAndRevertAsync()
        {
            // Arrange
            var services = new SettingsWindowTestServices();

            using var mainWindow = CreateMainWindow(services);

            var viewModel = new SettingsWindowViewModel(mainWindow, services, new TestSettingsDirectoryService());

            viewModel.SelectedGeneralSettingsCategory = viewModel.GeneralSettingsCategories.Single(
                item => item.Value == GeneralSettingsCategory.SpecialEffects);

            // Act
            viewModel.AnimateSpecialEffects = false;

            viewModel.SpecialEffectItems.Single(item => item.Kind == SpecialEffectKind.Easter).IsEnabled = false;

            viewModel.SelectedForcedSpecialEffect = viewModel.ForcedSpecialEffects.Single(
                item => item.Value == SpecialEffectKind.Halloween);

            await viewModel.ApplySettingsCommand.ExecuteAsync(null);

            // Assert
            Assert.IsTrue(viewModel.IsSpecialEffectsCategorySelected);
            Assert.IsTrue(mainWindow.SpecialEffectsEnabled);
            Assert.IsFalse(mainWindow.AnimateSpecialEffects);
            Assert.IsFalse(mainWindow.EnabledSpecialEffects.Contains(SpecialEffectKind.Easter));

            Assert.AreEqual(SpecialEffectKind.Halloween, mainWindow.ActiveSpecialEffect);

            // Act
            viewModel.SpecialEffectsEnabled = false;
            viewModel.RevertSettingsCommand.Execute(null);

            // Assert
            Assert.IsTrue(viewModel.SpecialEffectsEnabled);
            Assert.IsFalse(viewModel.AnimateSpecialEffects);

            Assert.AreEqual(SpecialEffectKind.Halloween, viewModel.SelectedForcedSpecialEffect.Value);
        }

        /// <summary>
        /// Verifies invalid numeric settings are rejected and revert restores live application values.
        /// </summary>
        [TestMethod]
        public async Task SettingsValidateAndRevertLiveValuesAsync()
        {
            // Arrange
            var services = new SettingsWindowTestServices();

            using var mainWindow = CreateMainWindow(services);

            // Act and assert
            var viewModel = new SettingsWindowViewModel(mainWindow, services, new TestSettingsDirectoryService());

            Assert.HasCount(3, viewModel.ThemeModes);
            Assert.HasCount(3, viewModel.TemperatureUnits);
            Assert.HasCount(2, viewModel.FontFamilies);

            Assert.IsNotEmpty(viewModel.SupportedLanguages);

            viewModel.SelectedThemeMode       = null;
            viewModel.SelectedTemperatureUnit = null;

            Assert.AreEqual(ApplicationThemeMode.System, viewModel.SelectedThemeMode.Value      );
            Assert.AreEqual(TemperatureUnit.Celsius    , viewModel.SelectedTemperatureUnit.Value);

            viewModel.FontSize = 0;
            await viewModel.ApplySettingsCommand.ExecuteAsync(null);

            Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.StatusText));

            viewModel.FontSize                            = 12;
            viewModel.InactiveTabUpdateIntervalMultiplier = 0;
            await viewModel.ApplySettingsCommand.ExecuteAsync(null);

            Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.StatusText));

            viewModel.InactiveTabUpdateIntervalMultiplier = 2;
            viewModel.PingCycleInterval                   = 0;
            await viewModel.ApplySettingsCommand.ExecuteAsync(null);

            Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.StatusText));

            viewModel.PingCycleInterval = HardwareMonitorSettings.MaximumPingCycleInterval + 1;
            await viewModel.ApplySettingsCommand.ExecuteAsync(null);

            Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.StatusText));

            viewModel.PingCycleInterval            = 5;
            viewModel.SensorHistoryDurationMinutes = 0;

            await viewModel.ApplySettingsCommand.ExecuteAsync(null);

            Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.StatusText));

            viewModel.SensorHistoryDurationMinutes = HardwareMonitorSettings.MaximumSensorHistoryDurationMinutes + 1;

            await viewModel.ApplySettingsCommand.ExecuteAsync(null);

            Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.StatusText));

            viewModel.FontFamily = null;
            viewModel.FontSize   = 99;
            viewModel.RevertSettingsCommand.Execute(null);

            Assert.AreEqual(mainWindow.FontFamily, viewModel.FontFamily);
            Assert.AreEqual(mainWindow.FontSize  , viewModel.FontSize  );
            Assert.AreEqual(mainWindow.SensorHistoryDurationMinutes, viewModel.SensorHistoryDurationMinutes);

            Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.StatusText));

            Assert.ThrowsExactly<ArgumentNullException>(
                () => new SettingsWindowViewModel(null, services, new TestSettingsDirectoryService()));

            Assert.ThrowsExactly<ArgumentNullException>(
                () => new SettingsWindowViewModel(mainWindow, null, new TestSettingsDirectoryService()));

            Assert.ThrowsExactly<ArgumentNullException>(
                () => new SettingsWindowViewModel(mainWindow, services, null));
        }

        /// <summary>
        /// Verifies valid settings apply every theme and close after saving.
        /// </summary>
        [TestMethod]
        [DoNotParallelize] // Changes the application-wide resource culture.
        public async Task ValidSettingsApplyAndSaveAllPresentationChoicesAsync()
        {
            // Arrange
            var services = new SettingsWindowTestServices();

            using var mainWindow = CreateMainWindow(services);

            int closed = 0;

            var viewModel = new SettingsWindowViewModel(mainWindow, services, new TestSettingsDirectoryService())
            {
                FontFamily                          = " Test Font ",
                FontSize                            = 15,
                InactiveTabUpdateIntervalMultiplier = 3,
                PingCycleInterval                   = 7,
                SensorHistoryDurationMinutes        = 30,
                SelectedTemperatureUnit             = null,
            };

            viewModel.CloseRequested += (_, _) => ++closed;

            // Act and assert
            foreach (var themeMode in viewModel.ThemeModes)
            {
                viewModel.SelectedThemeMode = themeMode;

                await viewModel.ApplySettingsCommand.ExecuteAsync(null);

                Assert.AreEqual(themeMode.Value, services.ThemeMode);
            }

            var originalCulture = Culture.GetCurrent();
            var targetLanguage  = viewModel.SupportedLanguages.Single(item => item.Name == "de-DE");

            try
            {
                // Arrange
                viewModel.SelectedTemperatureUnit = viewModel.TemperatureUnits.Single(item => item.Value == TemperatureUnit.Kelvin);
                viewModel.SelectedLanguage = targetLanguage;

                // Act
                await viewModel.ApplySettingsCommand.ExecuteAsync(null);

                // Assert
                Assert.AreEqual(TemperatureUnit.Kelvin, mainWindow.TemperatureUnit                    );
                Assert.AreEqual(3d                    , mainWindow.InactiveTabUpdateIntervalMultiplier);
                Assert.AreEqual(7                     , mainWindow.PingCycleInterval                  );
                Assert.AreEqual(30                    , mainWindow.SensorHistoryDurationMinutes      );
                Assert.AreEqual(15d                   , services.GlobalFontSize                       );
                Assert.AreEqual("Test Font"           , services.GlobalFontFamily                     );
                Assert.AreEqual(targetLanguage.Name   , mainWindow.Language                           );
                Assert.AreEqual(targetLanguage.Name   , Culture.GetCurrent().Name                     );

                Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.StatusText));
                Assert.AreEqual(0, closed);

                // Act
                await viewModel.SaveSettingsCommand.ExecuteAsync(null);

                // Assert
                Assert.AreEqual(1, closed);

                // Act
                viewModel.CloseSettingsCommand.Execute(null);

                // Assert
                Assert.AreEqual(2, closed);
            }
            finally
            {
                Culture.SetCurrent(originalCulture.Name);
            }
        }

        /// <summary>
        /// Verifies a settings write failure keeps the dialog open and allows a later save.
        /// </summary>
        [TestMethod]
        public async Task SettingsSaveFailureKeepsDialogOpenForRetryAsync()
        {
            // Arrange
            var services = new SettingsWindowTestServices
            {
                SaveException = new UnauthorizedAccessException("Settings file is temporarily locked."),
            };

            using var mainWindow = CreateMainWindow(services);

            int closed = 0;
            var viewModel = new SettingsWindowViewModel(mainWindow, services, new TestSettingsDirectoryService());

            viewModel.CloseRequested += (_, _) => ++closed;

            // Act
            await viewModel.SaveSettingsCommand.ExecuteAsync(null);

            // Assert
            Assert.AreEqual(0, closed);

            Assert.IsTrue(viewModel.StatusText.Contains("Settings file is temporarily locked.", StringComparison.Ordinal));

            // Act
            services.SaveException = null;

            await viewModel.SaveSettingsCommand.ExecuteAsync(null);

            // Assert
            Assert.AreEqual(1, closed);

            Assert.IsTrue(services.SaveCount > 1);
        }

        /// <summary>
        /// Verifies that the keyboard shortcut category is visible only when selected.
        /// </summary>
        [TestMethod]
        public void KeyboardShortcutCategoryFollowsSelection()
        {
            // Arrange
            var services = new SettingsWindowTestServices();

            using var mainWindow = CreateMainWindow(services);

            var viewModel = new SettingsWindowViewModel(mainWindow, services, new TestSettingsDirectoryService());
            var category  = viewModel.GeneralSettingsCategories.Single(item => item.Value == GeneralSettingsCategory.HotKeys);

            var selectionChanges = new List<bool>();

            viewModel.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(SettingsWindowViewModel.IsHotKeysCategorySelected))
                {
                    selectionChanges.Add(viewModel.IsHotKeysCategorySelected);
                }
            };

            // Act
            viewModel.SelectedGeneralSettingsCategory = category;
            viewModel.SelectedGeneralSettingsCategory = null;

            // Assert
            CollectionAssert.AreEqual(new[] { true, false }, selectionChanges);

            Assert.IsTrue(viewModel.IsClientPreferencesCategorySelected);
        }

        /// <summary>
        /// Checks that reordered hardware appears in the main window only after the changes are applied.
        /// Reverting a pending reorder restores the applied order.
        /// </summary>
        [TestMethod]
        public async Task HardwareDisplayOrderAppliesAndRevertsLocallyAsync()
        {
            // Arrange
            var services = new SettingsWindowTestServices();

            using var mainWindow = CreateMainWindow(services);

            var viewModel = new SettingsWindowViewModel(mainWindow, services, new TestSettingsDirectoryService());

            var firstItem = viewModel.HardwareDisplayOrderItems[0];
            var move = new ItemReorderRequestedEventArgs(firstItem, 0, 1);

            // Assert the general categories and boundary state.
            Assert.IsTrue(viewModel.IsClientPreferencesCategorySelected);
            Assert.IsFalse(viewModel.IsHardwareOrderCategorySelected);

            Assert.AreEqual(GeneralSettingsCategory.ClientPreferences, viewModel.SelectedGeneralSettingsCategory.Value);

            Assert.IsFalse(viewModel.MoveHardwareDisplayOrderUpCommand.CanExecute(firstItem));
            Assert.IsTrue(viewModel.MoveHardwareDisplayOrderDownCommand.CanExecute(firstItem));

            // Act and assert arrow-driven moves in both directions.
            viewModel.SelectedGeneralSettingsCategory = viewModel.GeneralSettingsCategories.First(item => item.Value == GeneralSettingsCategory.HardwareDisplayOrder);
            viewModel.MoveHardwareDisplayOrderDownCommand.Execute(firstItem);

            Assert.IsTrue(viewModel.IsHardwareOrderCategorySelected);

            Assert.AreSame(firstItem, viewModel.HardwareDisplayOrderItems[1]);

            Assert.IsTrue(viewModel.MoveHardwareDisplayOrderUpCommand.CanExecute(firstItem));

            viewModel.MoveHardwareDisplayOrderUpCommand.Execute(firstItem);

            Assert.AreSame(firstItem, viewModel.HardwareDisplayOrderItems[0]);
            Assert.AreSame(firstItem, viewModel.SelectedHardwareDisplayOrderItem);

            Assert.IsFalse(viewModel.MoveHardwareDisplayOrderUpCommand.CanExecute(firstItem));

            // Act
            viewModel.ReorderHardwareDisplayOrderCommand.Execute(move);

            // Assert
            Assert.IsTrue(move.Handled);

            Assert.AreEqual(HardwareKind.EmbeddedController, viewModel.HardwareDisplayOrderItems[0].HardwareKind);
            Assert.AreEqual(HardwareKind.SuperIO, mainWindow.HardwareDisplayOrder[0]);

            // Act
            await viewModel.ApplySettingsCommand.ExecuteAsync(null);

            // Assert
            Assert.AreEqual(HardwareKind.EmbeddedController, mainWindow.HardwareDisplayOrder[0]);
            Assert.AreEqual(HardwareKind.SuperIO, mainWindow.HardwareDisplayOrder[1]);

            // Act
            viewModel.HardwareDisplayOrderItems.Move(0, 2);
            viewModel.RevertSettingsCommand.Execute(null);

            // Assert
            Assert.AreEqual(HardwareKind.EmbeddedController, viewModel.HardwareDisplayOrderItems[0].HardwareKind);
            Assert.AreEqual(HardwareKind.SuperIO, viewModel.HardwareDisplayOrderItems[1].HardwareKind);
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates an empty main window suitable for settings tests.
        /// </summary>
        /// <param name="services">The shared isolated services.</param>
        /// <returns>The created main window.</returns>
        private static MainWindowViewModel CreateMainWindow(SettingsWindowTestServices services)
        {
            return new MainWindowViewModel(
                null,
                services,
                services,
                services,
                services,
                new HardwareMonitorSettings
                {
                    InitialSetupCompleted               = true,
                    FontFamily                          = "System",
                    FontSize                            = 12,
                    InactiveTabUpdateIntervalMultiplier = 5,
                    PingCycleInterval                   = 5,
                },
                services,
                services,
                services);
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Records requested settings-folder launches for verification.
        /// </summary>
        private sealed class TestSettingsDirectoryService : ISettingsDirectoryService
        {
            #region Properties

            /// <summary>
            /// Gets or sets the simulated launch result.
            /// </summary>
            public bool Result { get; set; }

            /// <summary>
            /// Gets the number of launch attempts.
            /// </summary>
            public int OpenCount { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public bool TryOpen()
            {
                ++OpenCount;

                return Result;
            }

            #endregion
        }

        /// <summary>
        /// Records requested tray login registration changes.
        /// </summary>
        private sealed class TestTrayStartupService : IHardwareMonitorTrayStartupService
        {
            #region Properties

            /// <summary>
            /// Gets how often the registration was applied.
            /// </summary>
            public int ApplyCount { get; private set; }

            /// <summary>
            /// Gets the last requested enabled state.
            /// </summary>
            public bool Enabled { get; private set; }

            /// <summary>
            /// Gets the last requested login state.
            /// </summary>
            public bool StartAtLogin { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public void Apply(bool enabled, bool startAtLogin)
            {
                ++ApplyCount;

                Enabled      = enabled;
                StartAtLogin = startAtLogin;
            }

            #endregion
        }

        #endregion
    }
}
