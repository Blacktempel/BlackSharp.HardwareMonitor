// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Collections;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.MVVM.ComponentModel;
using BlackSharp.MVVM.Models;
using CommunityToolkit.Mvvm.Input;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Edits a draft of on-screen display preferences for a settings dialog.
    /// </summary>
    public sealed class OnScreenDisplaySettingsWindowViewModel : ViewModelBase, ILocalizedViewModel
    {
        #region Constructor

        /// <summary>
        /// Creates an editable draft from the current display preferences.
        /// </summary>
        /// <param name="display">The display to configure.</param>
        public OnScreenDisplaySettingsWindowViewModel(OnScreenDisplayViewModel display)
        {
            _display          = display ?? throw new ArgumentNullException(nameof(display));
            _opacity          = display.Opacity;
            _fontScale        = display.FontScale;
            _width            = display.Width;
            _clickThrough     = display.ClickThrough;
            _alwaysOnTop      = display.AlwaysOnTop;
            _hideTitleBar     = display.HideTitleBar;
            _selectedCategory = Categories[0];

            SaveCommand   = new RelayCommand(Save);
            CancelCommand = new RelayCommand(RequestClose);

            LocalizedViewModelSubscriptions.Register(this);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Receives saved display preferences.
        /// </summary>
        private readonly OnScreenDisplayViewModel _display;

        private double _opacity;
        private double _fontScale;
        private double _width;
        private bool _clickThrough;
        private bool _alwaysOnTop;
        private bool _hideTitleBar;
        private SelectionItem<OnScreenDisplaySettingsCategory> _selectedCategory;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the minimum opacity accepted by the numeric input.
        /// </summary>
        public decimal MinimumOpacity => (decimal)OnScreenDisplaySettings.MinimumOpacity;

        /// <summary>
        /// Gets the maximum opacity accepted by the numeric input.
        /// </summary>
        public decimal MaximumOpacity => (decimal)OnScreenDisplaySettings.MaximumOpacity;

        /// <summary>
        /// Gets the minimum font scale accepted by the numeric input.
        /// </summary>
        public decimal MinimumFontScale => (decimal)OnScreenDisplaySettings.MinimumFontScale;

        /// <summary>
        /// Gets the maximum font scale accepted by the numeric input.
        /// </summary>
        public decimal MaximumFontScale => (decimal)OnScreenDisplaySettings.MaximumFontScale;

        /// <summary>
        /// Gets the minimum display width accepted by the numeric input.
        /// </summary>
        public decimal MinimumWidth => (decimal)OnScreenDisplaySettings.MinimumWidth;

        /// <summary>
        /// Gets the maximum display width accepted by the numeric input.
        /// </summary>
        public decimal MaximumWidth => (decimal)OnScreenDisplaySettings.MaximumWidth;

        /// <summary>
        /// Gets the sections available in the display settings dialog.
        /// </summary>
        public ObservableCollectionEx<SelectionItem<OnScreenDisplaySettingsCategory>> Categories { get; } = new(CreateCategories());

        /// <summary>
        /// Gets or sets the selected settings section.
        /// </summary>
        public SelectionItem<OnScreenDisplaySettingsCategory> SelectedCategory
        {
            get => _selectedCategory;
            set
            {
                if (SetField(ref _selectedCategory, value ?? Categories[0]))
                {
                    OnPropertyChanged(nameof(IsAppearanceCategorySelected));
                    OnPropertyChanged(nameof(IsWindowCategorySelected    ));
                }
            }
        }

        /// <summary>
        /// Gets whether the appearance settings are selected.
        /// </summary>
        public bool IsAppearanceCategorySelected => SelectedCategory?.Value == OnScreenDisplaySettingsCategory.Appearance;

        /// <summary>
        /// Gets whether the window settings are selected.
        /// </summary>
        public bool IsWindowCategorySelected => SelectedCategory?.Value == OnScreenDisplaySettingsCategory.Window;

        /// <summary>
        /// Gets or sets the draft display opacity.
        /// </summary>
        public double Opacity
        {
            get => _opacity;
            set => SetField(ref _opacity, value);
        }

        /// <summary>
        /// Gets or sets the draft font scale.
        /// </summary>
        public double FontScale
        {
            get => _fontScale;
            set => SetField(ref _fontScale, value);
        }

        /// <summary>
        /// Gets or sets the draft display width in device-independent pixels.
        /// </summary>
        public double Width
        {
            get => _width;
            set => SetField(ref _width, value);
        }

        /// <summary>
        /// Gets or sets the draft pointer pass-through preference.
        /// </summary>
        public bool ClickThrough
        {
            get => _clickThrough;
            set => SetField(ref _clickThrough, value);
        }

        /// <summary>
        /// Gets or sets the draft topmost preference.
        /// </summary>
        public bool AlwaysOnTop
        {
            get => _alwaysOnTop;
            set => SetField(ref _alwaysOnTop, value);
        }

        /// <summary>
        /// Gets or sets whether the draft hides the display's title controls.
        /// </summary>
        public bool HideTitleBar
        {
            get => _hideTitleBar;
            set => SetField(ref _hideTitleBar, value);
        }

        /// <summary>
        /// Gets the command that saves the draft and closes the dialog.
        /// </summary>
        public IRelayCommand SaveCommand { get; }

        /// <summary>
        /// Gets the command that discards the draft and closes the dialog.
        /// </summary>
        public IRelayCommand CancelCommand { get; }

        #endregion

        #region Private

        /// <summary>
        /// Updates the section labels and retains the current section.
        /// </summary>
        void ILocalizedViewModel.RefreshLocalization()
        {
            SelectedCategory = LocalizedChoices.Refresh(Categories, SelectedCategory, CreateCategories());
        }

        /// <summary>
        /// Creates the display settings sections with the current labels.
        /// </summary>
        /// <returns>The translated sections.</returns>
        private static SelectionItem<OnScreenDisplaySettingsCategory>[] CreateCategories() =>
        [
            new(OnScreenDisplaySettingsCategory.Appearance, LanguageResources.SettingsAppearanceCategoryHeader   ),
            new(OnScreenDisplaySettingsCategory.Window    , LanguageResources.OnScreenDisplayWindowCategoryHeader),
        ];

        /// <summary>
        /// Applies the draft preferences to the on-screen display.
        /// </summary>
        private void Save()
        {
            _display.Opacity      = Opacity;
            _display.FontScale    = FontScale;
            _display.Width        = Width;
            _display.AlwaysOnTop  = AlwaysOnTop;
            _display.ClickThrough = ClickThrough;
            _display.HideTitleBar = HideTitleBar;

            RequestClose();
        }

        /// <summary>
        /// Raises the close request for the settings dialog.
        /// </summary>
        private void RequestClose()
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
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
