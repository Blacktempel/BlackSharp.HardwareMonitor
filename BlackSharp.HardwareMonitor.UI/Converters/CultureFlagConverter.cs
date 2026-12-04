// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using BlackSharp.HardwareMonitor.UI.Icons;
using System.Globalization;

namespace BlackSharp.HardwareMonitor.UI.Converters
{
    /// <summary>
    /// Resolves a supported culture's region to an application-drawn color flag.
    /// </summary>
    public sealed class CultureFlagConverter : IValueConverter
    {
        #region Fields

        /// <summary>
        /// Reuses immutable drawings across both language selectors.
        /// </summary>
        private readonly Dictionary<string, DrawingImage> _flags = new(StringComparer.OrdinalIgnoreCase);

        #endregion

        #region Public

        /// <inheritdoc/>
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not string cultureName)
            {
                return null;
            }

            var separatorIndex = cultureName.LastIndexOf('-');

            if (separatorIndex < 0)
            {
                return null;
            }

            var regionCode = cultureName.Substring(separatorIndex + 1);

            lock (_flags)
            {
                if (!_flags.TryGetValue(regionCode, out var flag))
                {
                    flag = CultureFlagDrawings.Create(regionCode);

                    if (flag != null)
                    {
                        _flags.Add(regionCode, flag);
                    }
                }

                return flag;
            }
        }

        /// <inheritdoc/>
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return AvaloniaProperty.UnsetValue;
        }

        #endregion
    }
}
