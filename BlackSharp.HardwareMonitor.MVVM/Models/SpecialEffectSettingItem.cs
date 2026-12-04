// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.MVVM.ComponentModel;

namespace BlackSharp.HardwareMonitor.MVVM.Models
{
    /// <summary>
    /// Represents one selectable seasonal decoration in client settings.
    /// </summary>
    public sealed class SpecialEffectSettingItem : ViewModelBase
    {
        #region Constructor

        /// <summary>
        /// Initializes a seasonal decoration option.
        /// </summary>
        /// <param name="kind">The decoration type.</param>
        /// <param name="displayName">Its localized display name.</param>
        /// <param name="isEnabled">Whether its automatic display is enabled.</param>
        public SpecialEffectSettingItem(SpecialEffectKind kind, string displayName, bool isEnabled)
        {
            Kind        = kind;
            DisplayName = displayName;
            _isEnabled  = isEnabled;
        }

        #endregion

        #region Fields

        private bool _isEnabled;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the decoration type.
        /// </summary>
        public SpecialEffectKind Kind { get; }

        /// <summary>
        /// Gets the localized display name.
        /// </summary>
        public string DisplayName { get; }

        /// <summary>
        /// Gets or sets whether the decoration appears during its calendar window.
        /// </summary>
        public bool IsEnabled
        {
            get => _isEnabled;
            set => SetField(ref _isEnabled, value);
        }

        #endregion
    }
}
