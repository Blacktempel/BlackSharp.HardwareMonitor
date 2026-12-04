// SPDX-License-Identifier: MPL-2.0

using Avalonia.Data;
using Avalonia.Data.Converters;
using BlackSharp.HardwareMonitor.MVVM.Services;

namespace BlackSharp.HardwareMonitor.UI.Data
{
    /// <summary>
    /// Binds design metrics to the ratio between the current and default application font sizes.
    /// </summary>
    internal static class ScaledControlMetricBinding
    {
        #region Internal

        /// <summary>
        /// Creates a one-way binding that recalculates a control metric when the application font changes.
        /// </summary>
        /// <typeparam name="T">The target metric type.</typeparam>
        /// <param name="baseline">The metric at the default application font size.</param>
        /// <param name="scale">Applies the font-size ratio to the baseline metric.</param>
        /// <returns>The binding, using the baseline until a font size is available.</returns>
        internal static Binding Create<T>(T baseline, Func<T, double, T> scale)
        {
            return new Binding(nameof(IHardwareMonitorFontService.GlobalFontSize))
            {
                Source        = Global.FontManager,
                Mode          = BindingMode.OneWay,
                FallbackValue = baseline,
                Converter     = new FuncValueConverter<double, T>(size =>
                    double.IsFinite(size) && size > 0
                        ? scale(baseline, size / HardwareMonitorSettings.DefaultFontSize)
                        : baseline),
            };
        }

        #endregion
    }
}
