// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using BlackSharp.HardwareMonitor.UI.Converters;
using SkiaSharp;
using System.Globalization;
using MonitorCulture = BlackSharp.HardwareMonitor.Localization.Culture;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies the rendered flag decorations used by the language selector.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class CultureFlagRenderingTests
    {
        #region Fields

        /// <summary>
        /// Stores an interior landmark in each supported language flag.
        /// </summary>
        private static readonly FlagSample[] s_flags =
        [
            new("cs-CZ",        5, 24, new SKColor( 17,  69, 126)),
            new("da-DK",       21,  6, new SKColor(255, 255, 255)),
            new("de-DE",       30, 24, new SKColor(221,   0,   0)),
            new("en-US",       42,  1, new SKColor(178,  34,  52)),
            new("es-ES",       27, 23, new SKColor(170,  21,  27)),
            new("fi-FI",       23,  8, new SKColor(  0,  47, 108)),
            new("fr-FR",        7, 30, new SKColor(  0,  85, 164)),
            new("id-ID",       30,  7, new SKColor(206,  17,  38)),
            new("it-IT",        7, 30, new SKColor(  0, 146,  70)),
            new("ja-JP",       32, 24, new SKColor(188,   0,  45)),
            new("ko-KR",       32, 29, new SKColor(  0,  71, 160)),
            new("nb-NO",       22,  7, new SKColor(  0,  32,  91)),
            new("nl-NL",       30, 36, new SKColor( 33,  70, 139)),
            new("pl-PL",       30, 36, new SKColor(220,  20,  60)),
            new("pt-PT",       14, 23, new SKColor(255, 204,   0)),
            new("ro-RO",       30, 24, new SKColor(252, 209,  22)),
            new("ru-RU",       30, 24, new SKColor(  0,  57, 166)),
            new("sv-SE",       22,  8, new SKColor(254, 204,   0)),
            new("th-TH",       30, 24, new SKColor( 45,  42,  74)),
            new("tr-TR",       16, 24, new SKColor(255, 255, 255)),
            new("uk-UA",       30, 32, new SKColor(255, 215,   0)),
            new("vi-VN",       32, 24, new SKColor(255, 255,   0)),
            new("zh-Hans-CN",  14, 13, new SKColor(255, 222,   0)),
            new("zh-Hant-TW",  16, 12, new SKColor(255, 255, 255)),
        ];

        #endregion

        #region Public

        /// <summary>
        /// Verifies that each supported language flag renders its landmark and fills the full image at scaled sizes.
        /// </summary>
        [TestMethod]
        public async Task EverySupportedLanguageRendersACompleteFlag()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ScreenshotTestApplication));

            await session.Dispatch(() =>
            {
                // Arrange
                var converter = new CultureFlagConverter();
                var cultures  = MonitorCulture.SupportedCultures.Select(culture => culture.Name).ToArray();
                CollectionAssert.AreEquivalent(cultures, s_flags.Select(flag => flag.CultureName).ToArray());

                // Compare the landmark and canvas coverage of the flag for each supported language.
                foreach (var flag in s_flags)
                {
                    // Act
                    var drawing = converter.Convert(flag.CultureName, typeof(IImage), null, CultureInfo.InvariantCulture) as DrawingImage;
                    Assert.IsNotNull(drawing, flag.CultureName);
                    using var enlarged = RenderFlag(drawing, 128, 96);
                    using var compact  = RenderFlag(drawing, 32, 24);

                    // Assert
                    Assert.AreEqual(flag.ExpectedColor, enlarged.GetPixel(flag.X * 2 + 1, flag.Y * 2 + 1), flag.CultureName);
                    Assert.IsTrue(enlarged.Pixels.All(pixel => pixel.Alpha >= 180), flag.CultureName);
                    Assert.IsTrue(compact.Pixels.All(pixel => pixel.Alpha >= 180), flag.CultureName);
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that aliases of one region share the rendered flag and unsupported selections have no flag.
        /// </summary>
        [TestMethod]
        public async Task FlagConverterReusesRegionAliasesAndRejectsUnsupportedInputs()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ScreenshotTestApplication));

            await session.Dispatch(() =>
            {
                // Arrange
                var converter = new CultureFlagConverter();

                // Act
                var traditional = converter.Convert("zh-Hant-TW", typeof(IImage), null, CultureInfo.InvariantCulture);
                var alias       = converter.Convert("zh-tw", typeof(IImage), null, CultureInfo.InvariantCulture);
                var unsupported = converter.Convert("en-ZZ", typeof(IImage), null, CultureInfo.InvariantCulture);
                var neutral     = converter.Convert("en", typeof(IImage), null, CultureInfo.InvariantCulture);
                var nonText     = converter.Convert(null, typeof(IImage), null, CultureInfo.InvariantCulture);

                // Assert
                Assert.IsNotNull(traditional);
                Assert.AreSame(traditional, alias);
                Assert.IsNull(unsupported);
                Assert.IsNull(neutral);
                Assert.IsNull(nonText);
                Assert.AreSame(AvaloniaProperty.UnsetValue,
                    converter.ConvertBack(traditional, typeof(string), null, CultureInfo.InvariantCulture));
            }, CancellationToken.None);
        }

        #endregion

        #region Private

        /// <summary>
        /// Rasterizes the flag at the requested selector image size.
        /// </summary>
        /// <param name="flag">The vector flag emitted by the converter.</param>
        /// <param name="width">The width in pixels.</param>
        /// <param name="height">The height in pixels.</param>
        /// <returns>The decoded flag bitmap.</returns>
        private static SKBitmap RenderFlag(DrawingImage flag, int width, int height)
        {
            using var render = new RenderTargetBitmap(new PixelSize(width, height));

            using (var context = render.CreateDrawingContext())
            {
                context.DrawImage(flag, new Rect(flag.Size), new Rect(0, 0, width, height));
            }

            using var image = new MemoryStream();
            render.Save(image, PngBitmapEncoderOptions.Default);
            image.Position = 0;

            return SKBitmap.Decode(image);
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Identifies one pixel landmark in a language flag's native 64-by-48 artwork.
        /// </summary>
        /// <param name="CultureName">The selected culture.</param>
        /// <param name="X">The horizontal landmark coordinate.</param>
        /// <param name="Y">The vertical landmark coordinate.</param>
        /// <param name="ExpectedColor">The landmark color.</param>
        private sealed record FlagSample(string CultureName, int X, int Y, SKColor ExpectedColor);

        #endregion
    }
}
