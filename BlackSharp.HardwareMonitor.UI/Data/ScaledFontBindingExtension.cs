// SPDX-License-Identifier: MPL-2.0

using Avalonia.Data;
using BlackSharp.UI.Avalonia.Data;

namespace BlackSharp.HardwareMonitor.UI.Data
{
    /// <summary>
    /// Provides the scaled font binding extension implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class ScaledFontBindingExtension
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="ScaledFontBindingExtension"/> class.
        /// </summary>
        public ScaledFontBindingExtension()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ScaledFontBindingExtension"/> class.
        /// </summary>
        /// <param name="path">The platform path identifying the target resource.</param>
        public ScaledFontBindingExtension(string path)
        {
            Path = path;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the factor.
        /// </summary>
        public double Factor { get; set; } = 1.0;

        /// <summary>
        /// Gets or sets the mode.
        /// </summary>
        public BindingMode Mode { get; set; } = BindingMode.OneWay;

        /// <summary>
        /// Gets or sets the path.
        /// </summary>
        public string Path { get; set; } = "FontSize";

        /// <summary>
        /// Gets or sets the object that supplies the font size independently of the current data context.
        /// </summary>
        public object Source { get; set; }

        #endregion

        #region Public

        /// <summary>
        /// Processes provide value for the scaled font binding extension component.
        /// </summary>
        /// <param name="serviceProvider">The service provider used by the operation.</param>
        /// <returns>The value produced by provide value.</returns>
        public object ProvideValue(IServiceProvider serviceProvider)
        {
            return new ScaleFontBinding(Path, Factor, Mode)
            {
                Source = Source,
            };
        }

        #endregion
    }
}
