// SPDX-License-Identifier: MPL-2.0

using Avalonia.Data.Converters;
using System.Globalization;

namespace BlackSharp.HardwareMonitor.UI.Converters
{
    /// <summary>
    /// Adds available, non-negative layout lengths.
    /// </summary>
    public sealed class SumLayoutLengthsConverter : IMultiValueConverter
    {
        #region Public

        /// <inheritdoc/>
        public object Convert(IList<object> values, Type targetType, object parameter, CultureInfo culture)
        {
            double sum = 0;

            // Add each measured length that has resolved to a finite layout value.
            foreach (var value in values)
            {
                if (value is double length && double.IsFinite(length) && length >= 0)
                {
                    sum += length;
                }
            }

            return sum;
        }

        #endregion
    }
}
