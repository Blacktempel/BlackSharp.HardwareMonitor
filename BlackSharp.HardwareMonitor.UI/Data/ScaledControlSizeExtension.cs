// SPDX-License-Identifier: MPL-2.0

using Avalonia.Markup.Xaml;

namespace BlackSharp.HardwareMonitor.UI.Data
{
    /// <summary>
    /// Binds a device-independent length to the application font scale.
    /// </summary>
    public sealed class ScaledControlSizeExtension : MarkupExtension
    {
        #region Constructor

        /// <summary>
        /// Specifies the scalable length at the default font size.
        /// </summary>
        /// <param name="size">The scalable length in device-independent pixels.</param>
        public ScaledControlSizeExtension(double size)
        {
            _size = size;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Holds the scalable length at the default font size in device-independent pixels.
        /// </summary>
        private readonly double _size;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the scalable length at the default font size in device-independent pixels.
        /// </summary>
        public double FixedSize { get; set; }

        #endregion

        #region Public

        /// <summary>
        /// Creates the binding for the scaled length.
        /// </summary>
        /// <param name="serviceProvider">The XAML service provider.</param>
        /// <returns>The one-way font-scale binding.</returns>
        public override object ProvideValue(IServiceProvider serviceProvider)
        {
            var fixedSize = FixedSize;

            if (fixedSize == 0)
            {
                return ScaledControlMetricBinding.Create(_size, static (size, factor) => size * factor);
            }

            return ScaledControlMetricBinding.Create(fixedSize + _size,
                (size, factor) => fixedSize + (size - fixedSize) * factor);
        }

        #endregion
    }
}
