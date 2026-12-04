// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Markup.Xaml;

namespace BlackSharp.HardwareMonitor.UI.Data
{
    /// <summary>
    /// Binds a padding, margin or border thickness to the application font scale.
    /// </summary>
    public sealed class ScaledControlThicknessExtension : MarkupExtension
    {
        #region Constructors

        /// <summary>
        /// Specifies one baseline thickness for all sides.
        /// </summary>
        /// <param name="uniform">The baseline length on each side.</param>
        public ScaledControlThicknessExtension(double uniform)
            : this(uniform, uniform, uniform, uniform)
        {
        }

        /// <summary>
        /// Specifies symmetric baseline thicknesses for the horizontal and vertical sides.
        /// </summary>
        /// <param name="horizontal">The baseline length on the left and right.</param>
        /// <param name="vertical">The baseline length on the top and bottom.</param>
        public ScaledControlThicknessExtension(double horizontal, double vertical)
            : this(horizontal, vertical, horizontal, vertical)
        {
        }

        /// <summary>
        /// Specifies a baseline thickness for each side.
        /// </summary>
        /// <param name="left">The baseline left length.</param>
        /// <param name="top">The baseline top length.</param>
        /// <param name="right">The baseline right length.</param>
        /// <param name="bottom">The baseline bottom length.</param>
        public ScaledControlThicknessExtension(double left, double top, double right, double bottom)
        {
            _thickness = new Thickness(left, top, right, bottom);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Holds the thickness in device-independent pixels at the default font size.
        /// </summary>
        private readonly Thickness _thickness;

        #endregion

        #region Public

        /// <summary>
        /// Creates the binding for the scaled thickness.
        /// </summary>
        /// <param name="serviceProvider">The XAML service provider.</param>
        /// <returns>The one-way font-scale binding.</returns>
        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            return ScaledControlMetricBinding.Create(_thickness, static (value, factor) => new Thickness(
                value.Left * factor, value.Top * factor, value.Right * factor, value.Bottom * factor));
        }

        #endregion
    }
}
