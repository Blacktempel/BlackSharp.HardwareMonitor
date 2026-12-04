// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Models
{
    /// <summary>
    /// Stores client-side on-screen display preferences.
    /// </summary>
    public sealed class OnScreenDisplaySettings
    {
        #region Constants

        /// <summary>
        /// Defines the minimum display opacity.
        /// </summary>
        public const double MinimumOpacity = 0.3;

        /// <summary>
        /// Defines the maximum display opacity.
        /// </summary>
        public const double MaximumOpacity = 1.0;

        /// <summary>
        /// Defines the minimum display font scale.
        /// </summary>
        public const double MinimumFontScale = 0.75;

        /// <summary>
        /// Defines the maximum display font scale.
        /// </summary>
        public const double MaximumFontScale = 2.0;

        /// <summary>
        /// Defines the minimum display width in device-independent pixels.
        /// </summary>
        public const double MinimumWidth = 220;

        /// <summary>
        /// Defines the maximum display width in device-independent pixels.
        /// </summary>
        public const double MaximumWidth = 600;

        /// <summary>
        /// Defines the default display width in device-independent pixels.
        /// </summary>
        public const double DefaultWidth = 300;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets whether the on-screen display is shown when sensors are pinned.
        /// </summary>
        public bool IsEnabled { get; set; } = false;

        /// <summary>
        /// Gets or sets whether pointer input passes through the on-screen display window.
        /// </summary>
        public bool ClickThrough { get; set; } = false;

        /// <summary>
        /// Gets or sets whether the display remains above other windows.
        /// </summary>
        public bool AlwaysOnTop { get; set; } = false;

        /// <summary>
        /// Gets or sets whether the display shows its settings and close controls.
        /// </summary>
        public bool HideTitleBar { get; set; } = false;

        /// <summary>
        /// Gets or sets the opacity of the on-screen display window.
        /// </summary>
        public double Opacity { get; set; } = 0.75;

        /// <summary>
        /// Gets or sets the display font scale.
        /// </summary>
        public double FontScale { get; set; } = 1.0;

        /// <summary>
        /// Gets or sets the display width in device-independent pixels.
        /// </summary>
        public double Width { get; set; } = DefaultWidth;

        /// <summary>
        /// Gets or sets the saved horizontal screen position.
        /// </summary>
        public int? PositionX { get; set; }

        /// <summary>
        /// Gets or sets the saved vertical screen position.
        /// </summary>
        public int? PositionY { get; set; }

        /// <summary>
        /// Gets or sets the sensors shown in display order.
        /// </summary>
        public List<OnScreenDisplaySensorReference> Sensors { get; set; } = new();

        #endregion
    }
}
