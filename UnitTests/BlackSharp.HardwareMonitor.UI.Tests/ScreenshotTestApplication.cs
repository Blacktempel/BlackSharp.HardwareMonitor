// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Headless;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Supplies an offscreen Skia render target for screenshot tests.
    /// </summary>
    public sealed class ScreenshotTestApplication : Application
    {
        #region Public

        /// <summary>
        /// Configures the headless application with software drawing.
        /// </summary>
        /// <returns>The configured application builder.</returns>
        public static AppBuilder BuildAvaloniaApp()
        {
            return AppBuilder.Configure<ScreenshotTestApplication>()
                .UseSkia()
                .WithInterFont()
                .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
        }

        #endregion
    }
}
