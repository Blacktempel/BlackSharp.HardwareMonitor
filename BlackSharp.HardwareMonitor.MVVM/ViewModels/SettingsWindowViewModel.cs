// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Collections;
using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.MVVM.ComponentModel;
using BlackSharp.MVVM.Events;
using BlackSharp.MVVM.Models;
using BlackSharp.MVVM.Theming;
using CommunityToolkit.Mvvm.Input;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Edits client preferences, hardware display order and local tray behavior.
    /// </summary>
    public sealed class SettingsWindowViewModel : ViewModelBase
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="SettingsWindowViewModel"/> class.
        /// </summary>
        /// <param name="mainWindowViewModel">The main window view model containing application settings.</param>
        /// <param name="applicationRestartService">The service that confirms full reset and starts the reset process.</param>
        /// <param name="settingsDirectoryService">The file-manager access for the local settings directory.</param>
        /// <param name="trayStartupService">The service that manages tray login registration.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="mainWindowViewModel"/> is <see langword="null"/>.
        /// </exception>
        public SettingsWindowViewModel(
            MainWindowViewModel mainWindowViewModel,
            IApplicationRestartService applicationRestartService,
            ISettingsDirectoryService settingsDirectoryService,
            IHardwareMonitorTrayStartupService trayStartupService = null)
        {
            _mainWindowViewModel       = mainWindowViewModel       ?? throw new ArgumentNullException(nameof(mainWindowViewModel      ));
            _applicationRestartService = applicationRestartService ?? throw new ArgumentNullException(nameof(applicationRestartService));
            _settingsDirectoryService  = settingsDirectoryService  ?? throw new ArgumentNullException(nameof(settingsDirectoryService ));

            _trayStartupService        = trayStartupService;

            ApplySettingsCommand                = new AsyncRelayCommand(TryApplySettingsAsync);
            CloseSettingsCommand                = new RelayCommand(Close);
            FullResetCommand                    = new AsyncRelayCommand(FullResetAsync, () => !_fullResetInProgress);
            OpenSettingsDirectoryCommand        = new RelayCommand(OpenSettingsDirectory);
            RevertSettingsCommand               = new RelayCommand(() => RevertSettings(true));
            SaveSettingsCommand                 = new AsyncRelayCommand(SaveSettingsAsync);
            ReorderHardwareDisplayOrderCommand  = new RelayCommand<ItemReorderRequestedEventArgs>(ReorderHardwareDisplayOrder);
            MoveHardwareDisplayOrderUpCommand   = new RelayCommand<HardwareDisplayOrderItem>(item => MoveHardwareDisplayOrder(item, -1), item => CanMoveHardwareDisplayOrder(item, -1));
            MoveHardwareDisplayOrderDownCommand = new RelayCommand<HardwareDisplayOrderItem>(item => MoveHardwareDisplayOrder(item,  1), item => CanMoveHardwareDisplayOrder(item,  1));

            RefreshLocalizedChoices();

            RevertSettings(false);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Supplies full reset confirmation and restart actions.
        /// </summary>
        private readonly IApplicationRestartService         _applicationRestartService;

        /// <summary>
        /// Opens the current user's local BlackSharp settings directory.
        /// </summary>
        private readonly ISettingsDirectoryService          _settingsDirectoryService;

        /// <summary>
        /// Supplies current preferences and applies edited settings.
        /// </summary>
        private readonly MainWindowViewModel                _mainWindowViewModel;

        /// <summary>
        /// Applies the current user's tray startup registration.
        /// </summary>
        private readonly IHardwareMonitorTrayStartupService _trayStartupService;

        private string                                 _fontFamily = string.Empty;
        private double                                 _fontSize;
        private decimal                                _inactiveTabUpdateIntervalMultiplier;
        private decimal                                _pingCycleInterval;
        private decimal                                _sensorHistoryDurationMinutes;
        private SelectionItem<GeneralSettingsCategory> _selectedGeneralSettingsCategory;
        private HardwareDisplayOrderItem               _selectedHardwareDisplayOrderItem;
        private CultureItem                            _selectedLanguage;
        private SelectionItem<TemperatureUnit>         _selectedTemperatureUnit;
        private SelectionItem<ApplicationThemeMode>    _selectedThemeMode;
        private string                                 _statusText = string.Empty;
        private bool                                   _enableTrayIcon;
        private bool                                   _closeTrayOnServiceShutdown;
        private bool                                   _startTrayAtLogin;
        private bool                                   _specialEffectsEnabled;
        private bool                                   _animateSpecialEffects;
        private SelectionItem<SpecialEffectKind>       _selectedForcedSpecialEffect;

        /// <summary>
        /// Prevents a second reset request while the confirmation dialog is open.
        /// </summary>
        private bool                                   _fullResetInProgress;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the command that validates and applies edited preferences.
        /// </summary>
        public IAsyncRelayCommand ApplySettingsCommand { get; }

        /// <summary>
        /// Gets the command that closes the settings window.
        /// </summary>
        public IRelayCommand CloseSettingsCommand { get; }

        /// <summary>
        /// Gets the command that deletes local configuration and logs and restarts MOSAIC.
        /// </summary>
        public IAsyncRelayCommand FullResetCommand { get; }

        /// <summary>
        /// Gets the command that opens the local settings directory in the file manager.
        /// </summary>
        public IRelayCommand OpenSettingsDirectoryCommand { get; }

        /// <summary>
        /// Gets the command that reloads the current client preferences.
        /// </summary>
        public IRelayCommand RevertSettingsCommand { get; }

        /// <summary>
        /// Gets the command that applies preferences and closes the window.
        /// </summary>
        public IAsyncRelayCommand SaveSettingsCommand { get; }

        /// <summary>
        /// Gets the command that handles drag-and-drop changes to the local hardware order.
        /// </summary>
        public IRelayCommand<ItemReorderRequestedEventArgs> ReorderHardwareDisplayOrderCommand { get; }

        /// <summary>
        /// Gets the command that moves the selected hardware category one position upward.
        /// </summary>
        public IRelayCommand<HardwareDisplayOrderItem> MoveHardwareDisplayOrderUpCommand { get; }

        /// <summary>
        /// Gets the command that moves the selected hardware category one position downward.
        /// </summary>
        public IRelayCommand<HardwareDisplayOrderItem> MoveHardwareDisplayOrderDownCommand { get; }

        /// <summary>
        /// Gets the editable local display order of hardware categories.
        /// </summary>
        public ObservableCollectionEx<HardwareDisplayOrderItem> HardwareDisplayOrderItems { get; } = new();

        /// <summary>
        /// Gets the events eligible for automatic seasonal display.
        /// </summary>
        public ObservableCollectionEx<SpecialEffectSettingItem> SpecialEffectItems { get; } = new();

        /// <summary>
        /// Gets the choices for permanently displaying a seasonal decoration.
        /// </summary>
        public ObservableCollectionEx<SelectionItem<SpecialEffectKind>> ForcedSpecialEffects { get; private set; }

        /// <summary>
        /// Gets or sets whether seasonal decorations are enabled.
        /// </summary>
        public bool SpecialEffectsEnabled
        {
            get => _specialEffectsEnabled;
            set => SetField(ref _specialEffectsEnabled, value);
        }

        /// <summary>
        /// Gets or sets whether visible seasonal decorations animate.
        /// </summary>
        public bool AnimateSpecialEffects
        {
            get => _animateSpecialEffects;
            set => SetField(ref _animateSpecialEffects, value);
        }

        /// <summary>
        /// Gets or sets the decoration selected for permanent display.
        /// </summary>
        public SelectionItem<SpecialEffectKind> SelectedForcedSpecialEffect
        {
            get => _selectedForcedSpecialEffect;
            set => SetField(ref _selectedForcedSpecialEffect, value ?? ForcedSpecialEffects[0]);
        }

        /// <summary>
        /// Gets the categories available in the general settings tab.
        /// </summary>
        public ObservableCollectionEx<SelectionItem<GeneralSettingsCategory>> GeneralSettingsCategories { get; private set; }

        /// <summary>
        /// Gets whether the client preferences category is selected.
        /// </summary>
        public bool IsClientPreferencesCategorySelected => SelectedGeneralSettingsCategory?.Value == GeneralSettingsCategory.ClientPreferences;

        /// <summary>
        /// Gets whether the hardware order category is selected.
        /// </summary>
        public bool IsHardwareOrderCategorySelected => SelectedGeneralSettingsCategory?.Value == GeneralSettingsCategory.HardwareDisplayOrder;

        /// <summary>
        /// Gets whether the keyboard shortcuts category is selected.
        /// </summary>
        public bool IsHotKeysCategorySelected => SelectedGeneralSettingsCategory?.Value == GeneralSettingsCategory.HotKeys;

        /// <summary>
        /// Gets whether the tray category is selected.
        /// </summary>
        public bool IsTrayCategorySelected => SelectedGeneralSettingsCategory?.Value == GeneralSettingsCategory.Tray;

        /// <summary>
        /// Gets whether the application data category is selected.
        /// </summary>
        public bool IsApplicationDataCategorySelected => SelectedGeneralSettingsCategory?.Value == GeneralSettingsCategory.ApplicationData;

        /// <summary>
        /// Gets whether the seasonal decoration category is selected.
        /// </summary>
        public bool IsSpecialEffectsCategorySelected => SelectedGeneralSettingsCategory?.Value == GeneralSettingsCategory.SpecialEffects;

        /// <summary>
        /// Gets or sets whether the tray is enabled for this user.
        /// </summary>
        public bool EnableTrayIcon
        {
            get => _enableTrayIcon;
            set => SetField(ref _enableTrayIcon, value);
        }

        /// <summary>
        /// Gets or sets whether the tray closes when its service shuts down normally.
        /// </summary>
        public bool CloseTrayOnServiceShutdown
        {
            get => _closeTrayOnServiceShutdown;
            set => SetField(ref _closeTrayOnServiceShutdown, value);
        }

        /// <summary>
        /// Gets or sets whether the tray starts at this user's login.
        /// </summary>
        public bool StartTrayAtLogin
        {
            get => _startTrayAtLogin;
            set => SetField(ref _startTrayAtLogin, value);
        }

        /// <summary>
        /// Gets the application theme modes available for selection.
        /// </summary>
        public ObservableCollectionEx<SelectionItem<ApplicationThemeMode>> ThemeModes { get; private set; }

        /// <summary>
        /// Gets the temperature units available for sensor-value presentation.
        /// </summary>
        public ObservableCollectionEx<SelectionItem<TemperatureUnit>> TemperatureUnits { get; private set; }

        /// <summary>
        /// Gets the installed font families available for selection.
        /// </summary>
        public IReadOnlyList<string> FontFamilies => _mainWindowViewModel.FontFamilies;

        /// <summary>
        /// Gets the languages available for the client interface.
        /// </summary>
        public IReadOnlyList<CultureItem> SupportedLanguages => Culture.SupportedCultures;

        /// <summary>
        /// Gets or sets the font family.
        /// </summary>
        public string FontFamily
        {
            get => _fontFamily;
            set => SetField(ref _fontFamily, value ?? string.Empty);
        }

        /// <summary>
        /// Gets or sets the font size.
        /// </summary>
        public double FontSize
        {
            get => _fontSize;
            set => SetField(ref _fontSize, value);
        }

        /// <summary>
        /// Gets or sets the inactive tab update interval multiplier.
        /// </summary>
        public decimal InactiveTabUpdateIntervalMultiplier
        {
            get => _inactiveTabUpdateIntervalMultiplier;
            set => SetField(ref _inactiveTabUpdateIntervalMultiplier, value);
        }

        /// <summary>
        /// Gets or sets the ping cycle interval.
        /// </summary>
        public decimal PingCycleInterval
        {
            get => _pingCycleInterval;
            set => SetField(ref _pingCycleInterval, value);
        }

        /// <summary>
        /// Gets or sets how many minutes of live sensor history are retained.
        /// </summary>
        public decimal SensorHistoryDurationMinutes
        {
            get => _sensorHistoryDurationMinutes;
            set => SetField(ref _sensorHistoryDurationMinutes, value);
        }

        /// <summary>
        /// Gets the maximum permitted live sensor history duration in minutes.
        /// </summary>
        public decimal MaximumSensorHistoryDurationMinutes => HardwareMonitorSettings.MaximumSensorHistoryDurationMinutes;

        /// <summary>
        /// Gets or sets the selected category within the general settings tab.
        /// </summary>
        public SelectionItem<GeneralSettingsCategory> SelectedGeneralSettingsCategory
        {
            get => _selectedGeneralSettingsCategory;
            set
            {
                if (SetField(ref _selectedGeneralSettingsCategory, value ?? GeneralSettingsCategories.First()))
                {
                    OnPropertyChanged(nameof(IsClientPreferencesCategorySelected));
                    OnPropertyChanged(nameof(IsHardwareOrderCategorySelected    ));
                    OnPropertyChanged(nameof(IsTrayCategorySelected             ));
                    OnPropertyChanged(nameof(IsSpecialEffectsCategorySelected   ));
                    OnPropertyChanged(nameof(IsHotKeysCategorySelected          ));
                    OnPropertyChanged(nameof(IsApplicationDataCategorySelected  ));
                }
            }
        }

        /// <summary>
        /// Gets or sets the hardware category selected for keyboard-accessible movement.
        /// </summary>
        public HardwareDisplayOrderItem SelectedHardwareDisplayOrderItem
        {
            get => _selectedHardwareDisplayOrderItem;
            set
            {
                if (SetField(ref _selectedHardwareDisplayOrderItem, value))
                {
                    UpdateHardwareDisplayOrderMoveCommands();
                }
            }
        }

        /// <summary>
        /// Gets or sets the selected language.
        /// </summary>
        public CultureItem SelectedLanguage
        {
            get => _selectedLanguage;
            set => SetField(ref _selectedLanguage, value);
        }

        /// <summary>
        /// Gets or sets the selected temperature unit.
        /// </summary>
        public SelectionItem<TemperatureUnit> SelectedTemperatureUnit
        {
            get => _selectedTemperatureUnit;
            set => SetField(ref _selectedTemperatureUnit, value ?? TemperatureUnits[0]);
        }

        /// <summary>
        /// Gets or sets the status text.
        /// </summary>
        public string StatusText
        {
            get => _statusText;
            private set => SetField(ref _statusText, value ?? string.Empty);
        }

        /// <summary>
        /// Gets or sets the selected application theme mode.
        /// </summary>
        public SelectionItem<ApplicationThemeMode> SelectedThemeMode
        {
            get => _selectedThemeMode;
            set => SetField(ref _selectedThemeMode, value ?? ThemeModes[0]);
        }

        #endregion

        #region Private

        /// <summary>
        /// Applies client settings and reports file-system failures in the settings window.
        /// </summary>
        /// <returns><see langword="true"/> when the settings were saved and applied.</returns>
        private Task<bool> TryApplySettingsAsync()
        {
            try
            {
                return Task.FromResult(ApplySettings());
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                StatusText = LanguageResources.SettingsSaveFailed
                           + Environment.NewLine
                           + exception.GetBaseException().Message;

                return Task.FromResult(false);
            }
        }

        /// <summary>
        /// Opens the settings directory and reports when the file manager cannot be started.
        /// </summary>
        private void OpenSettingsDirectory()
        {
            StatusText = _settingsDirectoryService.TryOpen()
                ? string.Empty
                : LanguageResources.SettingsFolderOpenFailed;
        }

        /// <summary>
        /// Requests a full local reset after explicit user confirmation.
        /// </summary>
        private async Task FullResetAsync()
        {
            if (_fullResetInProgress)
            {
                return;
            }

            _fullResetInProgress = true;

            FullResetCommand.NotifyCanExecuteChanged();

            try
            {
                if (!await _applicationRestartService.ConfirmFullResetAsync())
                {
                    return;
                }

                if (!_applicationRestartService.TryRestartForFullReset())
                {
                    StatusText = LanguageResources.FullResetFailed;
                }
            }
            finally
            {
                _fullResetInProgress = false;

                FullResetCommand.NotifyCanExecuteChanged();
            }
        }

        /// <summary>
        /// Validates and applies the edited client preferences.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> when validation and required follow-up actions succeed; otherwise, <see langword="false"/>.
        /// </returns>
        private bool ApplySettings()
        {
            if (!ValidateSettings())
            {
                return false;
            }

            _mainWindowViewModel.ApplyFontSettings(FontSize, FontFamily);

            _mainWindowViewModel.ApplyHardwareDisplayOrder(HardwareDisplayOrderItems.Select(item => item.HardwareKind));

            _mainWindowViewModel.ApplyTemperatureUnit(SelectedTemperatureUnit?.Value ?? TemperatureUnit.Celsius);

            _mainWindowViewModel.ApplySpecialEffects(
                SpecialEffectsEnabled,
                AnimateSpecialEffects,
                SpecialEffectItems.Where(item => item.IsEnabled).Select(item => item.Kind),
                SelectedForcedSpecialEffect?.Value ?? SpecialEffectKind.Automatic);

            _mainWindowViewModel.ApplyInactiveTabUpdateIntervalMultiplier(decimal.ToDouble(InactiveTabUpdateIntervalMultiplier));

            _mainWindowViewModel.ApplyPingCycleInterval(decimal.ToInt32(PingCycleInterval));

            _mainWindowViewModel.ApplySensorHistoryDuration(decimal.ToInt32(SensorHistoryDurationMinutes));

            var traySettingsChanged = _mainWindowViewModel.EnableTrayIcon   != EnableTrayIcon
                                   || _mainWindowViewModel.StartTrayAtLogin != StartTrayAtLogin;

            _mainWindowViewModel.ApplyTraySettings(EnableTrayIcon, StartTrayAtLogin, CloseTrayOnServiceShutdown);

            try
            {
                if (traySettingsChanged)
                {
                    _trayStartupService?.Apply(EnableTrayIcon, StartTrayAtLogin);
                }
            }
            catch (Exception ex)
            {
                StatusText = string.Format(LanguageResources.TrayStartupFailedFormat, ex.GetBaseException().Message);

                return false;
            }

            ApplyTheme();

            if (_mainWindowViewModel.ApplyLanguageSetting(SelectedLanguage?.Name))
            {
                var selectedHardwareKind = SelectedHardwareDisplayOrderItem?.HardwareKind;

                RefreshLocalizedChoices();
                RevertSettings(false);

                SelectedHardwareDisplayOrderItem = HardwareDisplayOrderItems.FirstOrDefault(item => item.HardwareKind == selectedHardwareKind)
                                                ?? HardwareDisplayOrderItems.FirstOrDefault();
            }

            StatusText = LanguageResources.SettingsApplied;

            return true;
        }

        /// <summary>
        /// Recreates localized preference choices.
        /// </summary>
        private void RefreshLocalizedChoices()
        {
            var category = SelectedGeneralSettingsCategory?.Value;

            ForcedSpecialEffects = new()
            {
                new(SpecialEffectKind.Automatic    , LanguageResources.SpecialEffectsAutomatic   ),
                new(SpecialEffectKind.ValentinesDay, LanguageResources.SpecialEffectValentinesDay),
                new(SpecialEffectKind.Easter       , LanguageResources.SpecialEffectEaster       ),
                new(SpecialEffectKind.Halloween    , LanguageResources.SpecialEffectHalloween    ),
                new(SpecialEffectKind.Christmas    , LanguageResources.SpecialEffectChristmas    ),
                new(SpecialEffectKind.NewYearsEve  , LanguageResources.SpecialEffectNewYearsEve  ),
                new(SpecialEffectKind.NewYear      , LanguageResources.SpecialEffectNewYear      ),
            };

            GeneralSettingsCategories = new()
            {
                new(GeneralSettingsCategory.ClientPreferences   , LanguageResources.SettingsClientPreferencesCategoryHeader),
                new(GeneralSettingsCategory.HardwareDisplayOrder, LanguageResources.HardwareDisplayOrderHeader             ),
                new(GeneralSettingsCategory.Tray                , LanguageResources.TraySettingsHeader                     ),
                new(GeneralSettingsCategory.SpecialEffects      , LanguageResources.SpecialEffectsCategoryHeader           ),
                new(GeneralSettingsCategory.HotKeys             , LanguageResources.HotKeysHeader                          ),
                new(GeneralSettingsCategory.ApplicationData     , LanguageResources.ApplicationDataHeader                  ),
            };

            ThemeModes = new()
            {
                new(ApplicationThemeMode.System, LanguageResources.SystemThemeHeader),
                new(ApplicationThemeMode.Light , LanguageResources.LightThemeHeader ),
                new(ApplicationThemeMode.Dark  , LanguageResources.DarkThemeHeader  ),
            };

            TemperatureUnits = new()
            {
                new(TemperatureUnit.Celsius   , LanguageResources.TemperatureUnitCelsiusHeader   ),
                new(TemperatureUnit.Fahrenheit, LanguageResources.TemperatureUnitFahrenheitHeader),
                new(TemperatureUnit.Kelvin    , LanguageResources.TemperatureUnitKelvinHeader    ),
            };

            OnPropertyChanged(nameof(ForcedSpecialEffects      ));
            OnPropertyChanged(nameof(GeneralSettingsCategories ));
            OnPropertyChanged(nameof(ThemeModes                ));
            OnPropertyChanged(nameof(TemperatureUnits          ));

            SelectedGeneralSettingsCategory = GeneralSettingsCategories.FirstOrDefault(item => item.Value == category)
                                           ?? GeneralSettingsCategories[0];
        }

        /// <summary>
        /// Applies the selected light, dark or system theme.
        /// </summary>
        private void ApplyTheme()
        {
            switch (SelectedThemeMode?.Value ?? ApplicationThemeMode.System)
            {
                case ApplicationThemeMode.Light:
                {
                    _mainWindowViewModel.SetLightThemeCommand.Execute(null);
                } break;
                case ApplicationThemeMode.Dark:
                {
                    _mainWindowViewModel.SetDarkThemeCommand.Execute(null);
                } break;
                default:
                {
                    _mainWindowViewModel.SetSystemThemeCommand.Execute(null);
                } break;
            }
        }

        /// <summary>
        /// Requests that the settings window close.
        /// </summary>
        private void Close()
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Reloads editable values from the current application settings.
        /// </summary>
        /// <param name="showStatus">Whether to show a confirmation in the settings window.</param>
        private void RevertSettings(bool showStatus)
        {
            // Reload the latest main-window settings so repeated apply/revert reflects saved changes.
            FontSize                            = _mainWindowViewModel.FontSize;
            FontFamily                          = _mainWindowViewModel.FontFamily;
            InactiveTabUpdateIntervalMultiplier = (decimal)_mainWindowViewModel.InactiveTabUpdateIntervalMultiplier;
            PingCycleInterval                   = _mainWindowViewModel.PingCycleInterval;
            SensorHistoryDurationMinutes        = _mainWindowViewModel.SensorHistoryDurationMinutes;
            EnableTrayIcon                      = _mainWindowViewModel.EnableTrayIcon;
            CloseTrayOnServiceShutdown          = _mainWindowViewModel.CloseTrayOnServiceShutdown;
            StartTrayAtLogin                    = _mainWindowViewModel.StartTrayAtLogin;
            SpecialEffectsEnabled               = _mainWindowViewModel.SpecialEffectsEnabled;
            AnimateSpecialEffects               = _mainWindowViewModel.AnimateSpecialEffects;

            SpecialEffectItems.Clear();

            foreach (var kind in SpecialEffectSchedule.Available)
            {
                SpecialEffectItems.Add(new SpecialEffectSettingItem(
                    kind,
                    SpecialEffectNames.GetName(kind),
                    _mainWindowViewModel.EnabledSpecialEffects.Contains(kind)));
            }

            SelectedForcedSpecialEffect = ForcedSpecialEffects.FirstOrDefault(item => item.Value == _mainWindowViewModel.ForcedSpecialEffect)
                                       ?? ForcedSpecialEffects[0];

            SelectedLanguage = SupportedLanguages.FirstOrDefault(language => string.Equals(language.Name, _mainWindowViewModel.Language, StringComparison.OrdinalIgnoreCase)) ?? SupportedLanguages[0];

            SelectedTemperatureUnit = TemperatureUnits.First(item => item.Value == _mainWindowViewModel.TemperatureUnit);

            var themeMode = _mainWindowViewModel.IsLightTheme
                ? ApplicationThemeMode.Light
                : _mainWindowViewModel.IsDarkTheme
                    ? ApplicationThemeMode.Dark
                    : ApplicationThemeMode.System;

            SelectedThemeMode = ThemeModes.First(item => item.Value == themeMode);

            HardwareDisplayOrderItems.Clear();

            foreach (var hardwareKind in _mainWindowViewModel.HardwareDisplayOrder)
            {
                HardwareDisplayOrderItems.Add(new HardwareDisplayOrderItem(
                    hardwareKind,
                    HardwareMonitorTranslation.GetHardwareKindName(hardwareKind)));
            }

            SelectedHardwareDisplayOrderItem = HardwareDisplayOrderItems.FirstOrDefault();
            UpdateHardwareDisplayOrderMoveCommands();

            StatusText = showStatus
                ? LanguageResources.SettingsReverted
                : string.Empty;
        }

        /// <summary>
        /// Moves one category within the pending display order.
        /// </summary>
        /// <param name="e">The requested drag-and-drop move.</param>
        private void ReorderHardwareDisplayOrder(ItemReorderRequestedEventArgs e)
        {
            if (e?.Item is not HardwareDisplayOrderItem item
             || e.OldIndex < 0
             || e.OldIndex >= HardwareDisplayOrderItems.Count
             || e.NewIndex < 0
             || e.NewIndex >= HardwareDisplayOrderItems.Count
             || !ReferenceEquals(HardwareDisplayOrderItems[e.OldIndex], item))
            {
                return;
            }

            HardwareDisplayOrderItems.Move(e.OldIndex, e.NewIndex);

            SelectedHardwareDisplayOrderItem = item;

            UpdateHardwareDisplayOrderMoveCommands();

            e.Handled = true;
        }

        /// <summary>
        /// Gets whether the specified category can move in the requested direction.
        /// </summary>
        /// <param name="item">The category to move.</param>
        /// <param name="offset">The signed number of positions to move.</param>
        /// <returns><see langword="true"/> when the destination is within the list.</returns>
        private bool CanMoveHardwareDisplayOrder(HardwareDisplayOrderItem item, int offset)
        {
            var index = HardwareDisplayOrderItems.IndexOf(item);

            return index >= 0
                && index + offset >= 0
                && index + offset < HardwareDisplayOrderItems.Count;
        }

        /// <summary>
        /// Moves the specified category within the pending display order.
        /// </summary>
        /// <param name="item">The category to move.</param>
        /// <param name="offset">The signed number of positions to move.</param>
        private void MoveHardwareDisplayOrder(HardwareDisplayOrderItem item, int offset)
        {
            if (!CanMoveHardwareDisplayOrder(item, offset))
            {
                return;
            }

            var index = HardwareDisplayOrderItems.IndexOf(item);

            HardwareDisplayOrderItems.Move(index, index + offset);

            SelectedHardwareDisplayOrderItem = item;

            UpdateHardwareDisplayOrderMoveCommands();
        }

        /// <summary>
        /// Refreshes the availability of both movement commands after selection or order changes.
        /// </summary>
        private void UpdateHardwareDisplayOrderMoveCommands()
        {
            MoveHardwareDisplayOrderUpCommand  .NotifyCanExecuteChanged();
            MoveHardwareDisplayOrderDownCommand.NotifyCanExecuteChanged();
        }

        /// <summary>
        /// Applies the edited preferences and closes the settings window on success.
        /// </summary>
        /// <returns>A task that completes after the settings have been applied.</returns>
        private async Task SaveSettingsAsync()
        {
            if (await TryApplySettingsAsync())
            {
                Close();
            }
        }

        /// <summary>
        /// Validates font and timing values in the settings form.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> when all editable values are valid; otherwise, <see langword="false"/>.
        /// </returns>
        private bool ValidateSettings()
        {
            if (FontSize <= 0)
            {
                StatusText = LanguageResources.FontSizeInvalid;

                return false;
            }

            if (InactiveTabUpdateIntervalMultiplier < 1)
            {
                StatusText = LanguageResources.InactiveTabUpdateIntervalMultiplierInvalid;

                return false;
            }

            if (PingCycleInterval < 1
             || PingCycleInterval > HardwareMonitorSettings.MaximumPingCycleInterval)
            {
                StatusText = LanguageResources.PingCycleIntervalInvalid;

                return false;
            }

            if (SensorHistoryDurationMinutes < 1
             || SensorHistoryDurationMinutes > HardwareMonitorSettings.MaximumSensorHistoryDurationMinutes)
            {
                StatusText = LanguageResources.SensorHistoryDurationInvalid;

                return false;
            }

            return true;
        }

        #endregion

        #region Events

        /// <summary>
        /// Occurs when a command requests that the window close.
        /// </summary>
        public event EventHandler CloseRequested;

        #endregion
    }
}
