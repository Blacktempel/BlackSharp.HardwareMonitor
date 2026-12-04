// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using System.Globalization;

namespace BlackSharp.HardwareMonitor.UI.Converters
{
    /// <summary>
    /// Resolves a seasonal decoration to its layered vector illustration.
    /// </summary>
    public sealed class SpecialEffectIconImageConverter : IValueConverter
    {
        #region Public

        /// <inheritdoc/>
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var key = value is SpecialEffectKind kind
                ? kind switch
                {
                    SpecialEffectKind.ValentinesDay => "ValentinesDayEffectImage",
                    SpecialEffectKind.Easter        => "EasterEffectImage",
                    SpecialEffectKind.Christmas     => "ChristmasEffectImage",
                    SpecialEffectKind.NewYearsEve   => "NewYearsEveEffectImage",
                    SpecialEffectKind.NewYear       => "NewYearEffectImage",
                    _                               => string.Empty,
                }
                : string.Empty;

            return !string.IsNullOrEmpty(key) && Application.Current?.TryGetResource(key, null, out var resource) == true
                ? resource as DrawingImage
                : null;
        }

        /// <inheritdoc/>
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return AvaloniaProperty.UnsetValue;
        }

        #endregion
    }
}
