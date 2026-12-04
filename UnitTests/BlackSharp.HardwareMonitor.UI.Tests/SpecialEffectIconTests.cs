// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.UI.Converters;
using SkiaSharp;
using System.Globalization;
using System.Security.Cryptography;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies the layered header icons and background illustrations displayed by seasonal effects.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class SpecialEffectIconTests
    {
        #region Public

        /// <summary>
        /// Verifies that the header renders distinct, colored seasonal illustrations at both icon sizes.
        /// </summary>
        [TestMethod]
        public async Task SeasonalHeaderIconsRemainDistinctAtBothSizes()
        {
            // Arrange
            await using var renderer = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await renderer.Dispatch(() =>
            {
                // Arrange
                var converter      = new SpecialEffectIconImageConverter();
                var culture        = CultureInfo.InvariantCulture;
                var regularEffects = new[]
                {
                    SpecialEffectKind.ValentinesDay,
                    SpecialEffectKind.Easter,
                    SpecialEffectKind.Christmas,
                    SpecialEffectKind.NewYearsEve,
                    SpecialEffectKind.NewYear,
                };

                // Act
                var icons = regularEffects.Select(effect => converter.Convert(effect, typeof(IImage), null, culture)).ToList();
                Assert.IsTrue(Application.Current.TryGetResource("HalloweenPumpkinImage", null, out var pumpkin));
                icons.Add(pumpkin);

                // Assert
                Assert.IsNull(converter.Convert(null, typeof(IImage), null, culture));
                Assert.IsNull(converter.Convert("Unknown effect", typeof(IImage), null, culture));

                var rendered = new HashSet<string>(StringComparer.Ordinal);

                // Check that every seasonal illustration has visible color at both sizes and differs from the others.
                foreach (var icon in icons)
                {
                    Assert.IsInstanceOfType<DrawingImage>(icon);

                    var image = (DrawingImage)icon;
                    Assert.AreEqual(new Size(64, 64), image.Size);

                    using var small = Render(image, 24);
                    using var large = Render(image, 64);

                    int paintedSmall = small.Pixels.Count(pixel => pixel.Alpha > 96);
                    int paintedLarge = large.Pixels.Count(pixel => pixel.Alpha > 96);
                    Assert.IsGreaterThan(48, paintedSmall);
                    Assert.IsGreaterThan(paintedSmall * 5, paintedLarge);
                    Assert.IsGreaterThan(2, small.Pixels.Where(pixel => pixel.Alpha == byte.MaxValue).Distinct().Count());
                    Assert.AreEqual(0, small.GetPixel(0, 0).Alpha);

                    Assert.IsTrue(rendered.Add(Convert.ToHexString(SHA256.HashData(small.Bytes))));
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Checks that the seasonal effects have distinct backgrounds.
        /// Returning to a previous effect reuses its decoded image.
        /// </summary>
        [TestMethod]
        public async Task SeasonalBackgroundsAreDistinctAndReusedWhenSwitchingEffects()
        {
            // Arrange
            await using var renderer = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await renderer.Dispatch(() =>
            {
                // Arrange
                var converter = new SpecialEffectSceneConverter();
                var culture   = CultureInfo.InvariantCulture;
                var scenes    = new[]
                {
                    SpecialEffectKind.ValentinesDay,
                    SpecialEffectKind.Easter,
                    SpecialEffectKind.Halloween,
                    SpecialEffectKind.Christmas,
                    SpecialEffectKind.NewYearsEve,
                    SpecialEffectKind.NewYear,
                };

                // Act
                var images = scenes.Select(effect => (Bitmap)converter.Convert(effect, typeof(IImage), null, culture)).ToArray();
                var randomSelection = converter.Convert(SpecialEffectKind.Automatic, typeof(IImage), null, culture);
                var repeated = converter.Convert(SpecialEffectKind.ValentinesDay, typeof(IImage), null, culture);

                // Assert
                Assert.IsNull(randomSelection);
                Assert.AreSame(images[0], repeated);

                var signatures = new HashSet<string>(StringComparer.Ordinal);

                // Compare each image's rendered colors using the same compact sample size.
                foreach (var image in images)
                {
                    Assert.IsNotNull(image);
                    Assert.IsGreaterThan(image.PixelSize.Height, image.PixelSize.Width);

                    using var pixels = Render(image, 32);
                    Assert.IsGreaterThan(8, pixels.Pixels.Distinct().Count());
                    Assert.IsTrue(signatures.Add(Convert.ToHexString(SHA256.HashData(pixels.Bytes))));
                }
            }, CancellationToken.None);
        }

        #endregion

        #region Private

        /// <summary>
        /// Draws an icon into a transparent square of the given size.
        /// </summary>
        /// <param name="image">The resolved illustration.</param>
        /// <param name="size">The square's edge in pixels.</param>
        /// <returns>The decoded icon bitmap.</returns>
        private static SKBitmap Render(IImage image, int size)
        {
            using var bitmap = new RenderTargetBitmap(new PixelSize(size, size));

            using (var drawing = bitmap.CreateDrawingContext())
            {
                drawing.DrawImage(image, new Rect(image.Size), new Rect(0, 0, size, size));
            }

            using var stream = new MemoryStream();
            bitmap.Save(stream, PngBitmapEncoderOptions.Default);
            stream.Position = 0;

            return SKBitmap.Decode(stream);
        }

        #endregion
    }
}
