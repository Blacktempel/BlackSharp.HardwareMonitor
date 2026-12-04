// SPDX-License-Identifier: MPL-2.0

using Avalonia.Data.Converters;
using Avalonia.Styling;
using System.Globalization;

namespace BlackSharp.HardwareMonitor.UI.Converters
{
    /// <summary>
    /// Selects a ControlTheme from active above- and below-limit warning states.
    /// </summary>
    public sealed class SensorWarningControlThemeConverter : IMultiValueConverter
    {
        #region Properties

        /// <summary>
        /// Gets or sets the theme used when no warning is active.
        /// </summary>
        public ControlTheme NormalTheme { get; set; }

        /// <summary>
        /// Gets or sets the theme used for an active above-limit warning.
        /// </summary>
        public ControlTheme AboveTheme { get; set; }

        /// <summary>
        /// Gets or sets the theme used for an active below-limit warning.
        /// </summary>
        public ControlTheme BelowTheme { get; set; }

        #endregion

        #region Public

        /// <inheritdoc/>
        public object Convert(IList<object> values, Type targetType, object parameter, CultureInfo culture)
        {
            var above = values != null && values.Count > 0 && values[0] is true;
            var below = values != null && values.Count > 1 && values[1] is true;

            return above ? AboveTheme : below ? BelowTheme : NormalTheme;
        }

        #endregion
    }
}
