// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using System.Collections.Concurrent;
using System.Globalization;

namespace BlackSharp.HardwareMonitor.UI.Converters
{
    /// <summary>
    /// Resolves a seasonal effect to its window-sized decorative illustration.
    /// </summary>
    public sealed class SpecialEffectSceneConverter : IValueConverter
    {
        #region Fields

        /// <summary>
        /// Keeps decoded illustrations available when the user switches effects.
        /// </summary>
        private static readonly ConcurrentDictionary<SpecialEffectKind, Bitmap> s_scenes = new();

        #endregion

        #region Public

        /// <inheritdoc/>
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is not SpecialEffectKind kind || kind == SpecialEffectKind.Automatic)
            {
                return null;
            }

            return s_scenes.GetOrAdd(kind, static effect =>
            {
                var fileName = effect switch
                {
                    SpecialEffectKind.ValentinesDay => "ValentinesScene.png",
                    SpecialEffectKind.Easter        => "EasterScene.png",
                    SpecialEffectKind.Halloween     => "HalloweenScene.png",
                    SpecialEffectKind.Christmas     => "ChristmasScene.png",
                    SpecialEffectKind.NewYearsEve   => "NewYearsEveScene.png",
                    SpecialEffectKind.NewYear       => "NewYearScene.png",
                    _                               => throw new ArgumentOutOfRangeException(nameof(effect)),
                };

                var uri = new Uri($"avares://BlackSharp.HardwareMonitor.UI/Assets/Seasonal/{fileName}");
                using var stream = AssetLoader.Open(uri);

                return new Bitmap(stream);
            });
        }

        /// <inheritdoc/>
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return AvaloniaProperty.UnsetValue;
        }

        #endregion
    }
}
