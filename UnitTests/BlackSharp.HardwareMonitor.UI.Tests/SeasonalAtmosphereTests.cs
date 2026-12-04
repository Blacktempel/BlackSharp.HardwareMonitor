// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using BlackSharp.HardwareMonitor.UI.Animations;
using BlackSharp.HardwareMonitor.UI.Controls.Seasonal;
using SkiaSharp;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies the visible stages of seasonal decorations with offscreen software rendering.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class SeasonalAtmosphereTests
    {
        #region Fields

        /// <summary>
        /// Sets the width in pixels of the offscreen scene.
        /// </summary>
        private const int Width = 512;

        /// <summary>
        /// Sets the height in pixels of the offscreen scene.
        /// </summary>
        private const int Height = 360;

        #endregion

        #region Public

        /// <summary>
        /// Verifies that Halloween decorations move, remain clipped and disappear when animations are disabled.
        /// </summary>
        [TestMethod]
        public async Task HalloweenDecorationsMoveAndRespectTheAnimationOption()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ScreenshotTestApplication));

            await session.Dispatch(() =>
            {
                // Arrange
                var halloween = new HalloweenAtmosphere();
                Arrange(halloween, Width / 2);
                var initial = DrawFrame(halloween);

                // Act
                halloween.AdvanceAnimation(0.5);
                var animated = DrawFrame(halloween);

                halloween.IsAnimated = false;
                var disabled = DrawFrame(halloween);

                // Assert
                Assert.IsGreaterThan(0, CountVisiblePixels(initial));
                Assert.IsFalse(initial.SequenceEqual(animated));
                Assert.AreEqual(0, CountVisiblePixels(disabled));

                // Check that every pixel outside the arranged overlay stays transparent.
                for (int y = 0; y < Height; ++y)
                {
                    Assert.IsTrue(animated.AsSpan(y * Width + Width / 2, Width / 2).IndexOfAnyExcept(default(SKColor)) < 0);
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Checks that the Advent scene lights the candles and draws the sleigh only during its crossing.
        /// </summary>
        [TestMethod]
        public async Task ChristmasRendersAdventFlamesAndACompleteSleighVisit()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ScreenshotTestApplication));

            await session.Dispatch(() =>
            {
                // Arrange
                var unlit = new ChristmasAtmosphere(new CalendarClock(new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero)));
                var lit   = new ChristmasAtmosphere(new CalendarClock(new DateTimeOffset(2026, 12, 25, 12, 0, 0, TimeSpan.Zero)));
                Arrange(unlit, Width);
                Arrange(lit, Width);

                var wreath = DrawFrame(unlit);
                var advent = DrawFrame(lit);

                // Act
                lit.AdvanceAnimation(3.1);
                lit.AdvanceAnimation(3.5);
                var crossing = DrawFrame(lit);

                lit.AdvanceAnimation(12);
                var departed = DrawFrame(lit);

                // Assert
                int skyEnd = 185 * Width;
                Assert.IsGreaterThan(CountWarmPixels(wreath.AsSpan(skyEnd)) + 10, CountWarmPixels(advent.AsSpan(skyEnd)));
                Assert.AreEqual(0, CountWarmPixels(advent.AsSpan(0, skyEnd)));
                Assert.IsGreaterThan(50, CountWarmPixels(crossing.AsSpan(0, skyEnd)));
                Assert.AreEqual(0, CountWarmPixels(departed.AsSpan(0, skyEnd)));
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that the Easter rabbit appears over the moving spring decorations in a simulated crossing.
        /// </summary>
        [TestMethod]
        public async Task EasterRabbitCrossesTheLowerPartOfTheScene()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ScreenshotTestApplication));

            await session.Dispatch(() =>
            {
                // Arrange
                var easter = new EasterAtmosphere();
                Arrange(easter, Width);

                int lowerHalf = Width * Height / 2;
                var spring    = CountVisiblePixels(DrawFrame(easter).AsSpan(lowerHalf));
                int maximum   = 0;

                // Act
                // Advance the hopping rabbit and sample the scenery throughout one crossing.
                for (int frame = 0; frame < 170; ++frame)
                {
                    easter.AdvanceAnimation(0.1);

                    if (frame % 3 == 0)
                    {
                        maximum = Math.Max(maximum, CountVisiblePixels(DrawFrame(easter).AsSpan(lowerHalf)));
                    }
                }

                // Assert
                Assert.IsGreaterThan(spring + 1_500, maximum);
            }, CancellationToken.None);
        }

        /// <summary>
        /// Checks that a firework launches, expands, then fades back to a blank scene.
        /// </summary>
        [TestMethod]
        public async Task FireworkExpandsThenFadesIntoItsNextDelay()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ScreenshotTestApplication));

            await session.Dispatch(() =>
            {
                // Arrange
                var burst = new FireworkBurst(0.25);
                var delay = CountVisiblePixels(DrawFrame(burst));

                // Act
                burst.Advance(0.3);
                burst.Advance(0.4);
                var rocket = CountVisiblePixels(DrawFrame(burst));

                burst.Advance(1.4);
                burst.Advance(0.35);
                var sparks = CountVisiblePixels(DrawFrame(burst));

                burst.Advance(1.7);
                var faded = CountVisiblePixels(DrawFrame(burst));

                burst.Advance(0.1);
                var reset = CountVisiblePixels(DrawFrame(burst));

                // Assert
                Assert.AreEqual(0, delay);
                Assert.IsGreaterThan(0, rocket);
                Assert.IsGreaterThan(rocket * 2, sparks);
                Assert.IsLessThan(sparks, faded);
                Assert.AreEqual(0, reset);
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that the remaining animated scenes render visible decorations and respond to advancing frames.
        /// </summary>
        /// <param name="occasion">The scene to render.</param>
        [TestMethod]
        [DataRow("Valentines")]
        [DataRow("NewYear")]
        [DataRow("NewYearsEve")]
        public async Task FestiveScenesRenderMovingDecorations(string occasion)
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ScreenshotTestApplication));

            await session.Dispatch(() =>
            {
                // Arrange
                AnimatedAtmosphere overlay = occasion switch
                {
                    "Valentines"  => new ValentinesAtmosphere(),
                    "NewYear"     => new NewYearAtmosphere(),
                    "NewYearsEve" => new NewYearsEveAtmosphere(),
                    _            => throw new ArgumentOutOfRangeException(nameof(occasion)),
                };
                Arrange(overlay, Width);
                var first = DrawFrame(overlay);

                // Act
                overlay.AdvanceAnimation(0.75);
                var moved = DrawFrame(overlay);

                // Assert
                Assert.IsGreaterThan(0, CountVisiblePixels(first));
                Assert.IsGreaterThan(0, CountVisiblePixels(moved));
                Assert.IsFalse(first.SequenceEqual(moved));
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that attaching the overlay produces frames and detaching it stops its animation clock.
        /// </summary>
        [TestMethod]
        public async Task AttachedDecorationMovesAndDetachingItStopsTheClock()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ScreenshotTestApplication));

            var detachedSceneUnchanged = await session.Dispatch<bool>(async () =>
            {
                // Arrange
                var probe     = new FrameProbe();
                var halloween = new HalloweenAtmosphere();
                var scene     = new Grid { Children = { halloween, probe } };
                var window    = new Window { Width = Width, Height = Height, Content = scene };

                try
                {
                    window.Show();
                    Dispatcher.UIThread.RunJobs();
                    var initial = DrawFrame(halloween);

                    // Act
                    // Wait for several frames from the sibling control in the same visual tree.
                    for (int index = 0; index < 3; ++index)
                    {
                        await probe.NextFrame.WaitAsync(TimeSpan.FromSeconds(5));
                    }

                    var moved = DrawFrame(halloween);

                    scene.Children.Remove(halloween);
                    Arrange(halloween, Width);
                    var detached = DrawFrame(halloween);

                    // Keep the comparison clock active after the Halloween control has detached.
                    for (int index = 0; index < 3; ++index)
                    {
                        await probe.NextFrame.WaitAsync(TimeSpan.FromSeconds(5));
                    }

                    var later = DrawFrame(halloween);

                    // Assert
                    Assert.IsGreaterThan(0, CountVisiblePixels(detached));
                    Assert.IsFalse(initial.SequenceEqual(moved));

                    return detached.SequenceEqual(later);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);

            // Assert
            Assert.IsTrue(detachedSceneUnchanged);
        }

        #endregion

        #region Private

        /// <summary>
        /// Arranges the overlay within the offscreen canvas.
        /// </summary>
        /// <param name="overlay">The decoration to arrange.</param>
        /// <param name="width">The logical width of the overlay.</param>
        private static void Arrange(AnimatedAtmosphere overlay, int width)
        {
            var size = new Size(width, Height);
            overlay.Measure(size);
            overlay.Arrange(new Rect(size));
        }

        /// <summary>
        /// Draws the arranged atmosphere to a transparent bitmap.
        /// </summary>
        /// <param name="overlay">The atmosphere to draw.</param>
        /// <returns>The scene's pixels in row order.</returns>
        private static SKColor[] DrawFrame(AnimatedAtmosphere overlay)
        {
            using var bitmap = new RenderTargetBitmap(new PixelSize(Width, Height));

            using (var context = bitmap.CreateDrawingContext())
            {
                overlay.Render(context);
            }

            return ReadPixels(bitmap);
        }

        /// <summary>
        /// Draws the simulated firework to a transparent bitmap.
        /// </summary>
        /// <param name="firework">The firework to draw.</param>
        /// <returns>The scene's pixels in row order.</returns>
        private static SKColor[] DrawFrame(FireworkBurst firework)
        {
            using var bitmap = new RenderTargetBitmap(new PixelSize(Width, Height));

            using (var context = bitmap.CreateDrawingContext())
            {
                firework.Render(context, new Size(Width, Height));
            }

            return ReadPixels(bitmap);
        }

        /// <summary>
        /// Reads pixels including alpha from the software-rendered bitmap.
        /// </summary>
        /// <param name="bitmap">The rendered Avalonia bitmap.</param>
        /// <returns>The decoded pixels in row order.</returns>
        private static SKColor[] ReadPixels(RenderTargetBitmap bitmap)
        {
            using var stream = new MemoryStream();
            bitmap.Save(stream, PngBitmapEncoderOptions.Default);
            stream.Position = 0;
            using var decoded = SKBitmap.Decode(stream);

            return decoded.Pixels;
        }

        /// <summary>
        /// Counts pixels with visible color contributions.
        /// </summary>
        /// <param name="pixels">The scene region.</param>
        /// <returns>The number of visible pixels.</returns>
        private static int CountVisiblePixels(ReadOnlySpan<SKColor> pixels)
        {
            int count = 0;

            // Count decorated pixels with at least a small visible contribution.
            foreach (var pixel in pixels)
            {
                if (pixel.Alpha > 24)
                {
                    ++count;
                }
            }

            return count;
        }

        /// <summary>
        /// Counts visible pixels with a dominant red channel.
        /// </summary>
        /// <param name="pixels">The scene region.</param>
        /// <returns>The number of visible warm pixels.</returns>
        private static int CountWarmPixels(ReadOnlySpan<SKColor> pixels)
        {
            int count = 0;

            // Count pixels whose red contribution is stronger than both cooler channels.
            foreach (var pixel in pixels)
            {
                if (pixel.Alpha > 24 && pixel.Red > pixel.Green + 18 && pixel.Red > pixel.Blue + 28)
                {
                    ++count;
                }
            }

            return count;
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Signals each frame received from the live animation timer.
        /// </summary>
        private sealed class FrameProbe : AnimatedAtmosphere
        {
            /// <summary>
            /// Stores the signal for the next advancing frame.
            /// </summary>
            private TaskCompletionSource _nextFrame = new(TaskCreationOptions.RunContinuationsAsynchronously);

            /// <summary>
            /// Gets a task that completes at the next frame.
            /// </summary>
            public Task NextFrame => _nextFrame.Task;

            /// <inheritdoc/>
            protected override void AdvanceFrame(double seconds)
            {
                var current = _nextFrame;
                _nextFrame = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                current.SetResult();
            }

            /// <inheritdoc/>
            protected override void RenderFrame(DrawingContext context)
            {
            }
        }

        /// <summary>
        /// Supplies a fixed local date for a rendered Advent scene.
        /// </summary>
        private sealed class CalendarClock : TimeProvider
        {
            /// <summary>
            /// Initializes the clock with one UTC timestamp.
            /// </summary>
            /// <param name="utcNow">The timestamp returned by the clock.</param>
            public CalendarClock(DateTimeOffset utcNow)
            {
                _utcNow = utcNow;
            }

            /// <summary>
            /// Stores the clock's fixed timestamp.
            /// </summary>
            private readonly DateTimeOffset _utcNow;

            /// <inheritdoc/>
            public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

            /// <inheritdoc/>
            public override DateTimeOffset GetUtcNow() => _utcNow;
        }

        #endregion
    }
}
