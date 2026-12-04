// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data.Converters;
using System.Globalization;

namespace BlackSharp.HardwareMonitor.UI.Converters
{
    /// <summary>
    /// Converts a scaled numeric length to a pixel-based <see cref="GridLength"/>.
    /// </summary>
    public sealed class ScaledGridLengthConverter : IValueConverter
    {
        #region Properties

        /// <summary>
        /// Gets or sets the multiplier applied to the input length.
        /// </summary>
        public double Factor { get; set; } = 1;

        #endregion

        #region Public

        /// <inheritdoc/>
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not double length)
            {
                return AvaloniaProperty.UnsetValue;
            }

            var scaledLength = length * Factor;

            return double.IsFinite(scaledLength) && scaledLength >= 0
                 ? new GridLength(scaledLength)
                 : AvaloniaProperty.UnsetValue;
        }

        /// <inheritdoc/>
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return AvaloniaProperty.UnsetValue;
        }

        #endregion
    }
}
