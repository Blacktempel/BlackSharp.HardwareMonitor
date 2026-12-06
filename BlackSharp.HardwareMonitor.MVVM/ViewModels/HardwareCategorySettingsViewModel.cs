// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.MVVM.ComponentModel;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Provides the discovery switch and interval editors for one hardware category.
    /// </summary>
    public sealed class HardwareCategorySettingsViewModel : ViewModelBase
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="HardwareCategorySettingsViewModel"/> class.
        /// </summary>
        /// <param name="hardwareKind">The hardware category represented by the row.</param>
        /// <param name="displayName">The localized category name.</param>
        /// <param name="isHardwareEnabled">Whether discovery of the hardware category is enabled.</param>
        /// <param name="canChangeHardwareSelection">Whether the hardware selection can be changed.</param>
        /// <param name="polling">The polling interval editor.</param>
        /// <param name="rediscovery">The rediscovery interval editor, or <see langword="null"/> for a non-periodic category.</param>
        /// <exception cref="ArgumentNullException"><paramref name="polling"/> is null.</exception>
        public HardwareCategorySettingsViewModel(
            HardwareKind hardwareKind,
            string displayName,
            bool isHardwareEnabled,
            bool canChangeHardwareSelection,
            HardwareCategoryIntervalSettingsViewModel polling,
            HardwareCategoryIntervalSettingsViewModel rediscovery = null)
        {
            HardwareKind               = hardwareKind;
            DisplayName                = displayName ?? string.Empty;
            CanChangeHardwareSelection = canChangeHardwareSelection;
            Polling                    = polling ?? throw new ArgumentNullException(nameof(polling));
            Rediscovery                = rediscovery;
            _isHardwareEnabled         = isHardwareEnabled;
        }

        #endregion

        #region Fields

        private string _displayName;

        /// <summary>
        /// Stores whether discovery of this hardware category is enabled.
        /// </summary>
        private bool _isHardwareEnabled;

        #endregion

        #region Properties

        /// <summary>
        /// Gets whether the hardware selection can be changed.
        /// </summary>
        public bool CanChangeHardwareSelection { get; }

        /// <summary>
        /// Gets the localized category name.
        /// </summary>
        public string DisplayName
        {
            get => _displayName;
            private set => SetField(ref _displayName, value);
        }

        /// <summary>
        /// Gets the hardware category represented by this row.
        /// </summary>
        public HardwareKind HardwareKind { get; }

        /// <summary>
        /// Gets whether the category supports periodic rediscovery.
        /// </summary>
        public bool HasRediscovery => Rediscovery != null;

        /// <summary>
        /// Gets or sets whether discovery of this hardware category is enabled.
        /// </summary>
        public bool IsHardwareEnabled
        {
            get => _isHardwareEnabled;
            set => SetField(ref _isHardwareEnabled, value);
        }

        /// <summary>
        /// Gets the polling interval editor.
        /// </summary>
        public HardwareCategoryIntervalSettingsViewModel Polling { get; }

        /// <summary>
        /// Gets the rediscovery interval editor for periodic providers.
        /// </summary>
        public HardwareCategoryIntervalSettingsViewModel Rediscovery { get; }

        #endregion

        #region Internal

        /// <summary>
        /// Updates the category name and its interval tooltips.
        /// </summary>
        /// <param name="displayName">The translated category name.</param>
        internal void RefreshLocalization(string displayName)
        {
            DisplayName = displayName;

            Polling.RefreshLocalization(
                LanguageResources.UseDefaultUpdateIntervalToolTip,
                LanguageResources.HardwareCategoryUpdateIntervalToolTip);

            Rediscovery?.RefreshLocalization(
                LanguageResources.HardwareProviderRediscoveryIntervalToolTip,
                LanguageResources.HardwareProviderRediscoveryIntervalToolTip);
        }

        #endregion
    }
}
