// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Markup.Xaml;

namespace BlackSharp.HardwareMonitor.UI.Data
{
    /// <summary>
    /// Binds a uniform corner radius to the application font scale.
    /// </summary>
    public sealed class ScaledControlCornerRadiusExtension : MarkupExtension
    {
        #region Constructor

        /// <summary>
        /// Specifies the radius at the default font size.
        /// </summary>
        /// <param name="radius">The baseline radius of each corner.</param>
        public ScaledControlCornerRadiusExtension(double radius)
        {
            _radius = new CornerRadius(radius);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Holds the corner radius at the default font size.
        /// </summary>
        private readonly CornerRadius _radius;

        #endregion

        #region Public

        /// <summary>
        /// Creates the binding for the scaled radius.
        /// </summary>
        /// <param name="serviceProvider">The XAML service provider.</param>
        /// <returns>The one-way font-scale binding.</returns>
        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            return ScaledControlMetricBinding.Create(_radius,
                static (radius, factor) => new CornerRadius(radius.TopLeft * factor));
        }

        #endregion
    }
}
