// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.UI.Animations;
using BlackSharp.HardwareMonitor.UI.Utilities;

namespace BlackSharp.HardwareMonitor.UI.Controls.Seasonal
{
    /// <summary>
    /// Animates Christmas snowfall, an Advent wreath and Santa's passing sleigh.
    /// </summary>
    public sealed class ChristmasAtmosphere : AnimatedAtmosphere
    {
        #region Constructor

        /// <summary>
        /// Creates a dense field of independently drifting snowflakes.
        /// </summary>
        public ChristmasAtmosphere()
            : this(TimeProvider.System)
        {
        }

        /// <summary>
        /// Creates the snowfall and selects the clock used for the Advent candles.
        /// </summary>
        /// <param name="timeProvider">The clock supplying the local date.</param>
        internal ChristmasAtmosphere(TimeProvider timeProvider)
        {
            _timeProvider       = timeProvider;
            _snowflakes         = Enumerable.Range(0, 92).Select(_ => new SeasonalParticle(3)).ToArray();
            _flightDelaySeconds = 1 + CryptographicRandom.NextDouble() * 2;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Colors small falling snowflakes.
        /// </summary>
        private static readonly IBrush s_snowBrush = new ImmutableSolidColorBrush(Color.FromArgb(160, 218, 239, 255));

        /// <summary>
        /// Draws crossed arms on larger snowflakes.
        /// </summary>
        private static readonly ImmutablePen s_snowPen = new(new ImmutableSolidColorBrush(Color.FromArgb(170, 220, 242, 255)), 1);

        /// <summary>
        /// Loads the illustrated sleigh and reindeer once for repeated visits.
        /// </summary>
        private static readonly Lazy<Bitmap> s_sleighImage = new(() => LoadSeasonalImage("ChristmasSleigh.png"));

        /// <summary>
        /// Loads the illustrated Advent wreath once for repeated frames.
        /// </summary>
        private static readonly Lazy<Bitmap> s_wreathImage = new(() => LoadSeasonalImage("AdventWreath.png"));

        /// <summary>
        /// Colors the holders beneath the four Advent candles.
        /// </summary>
        private static readonly IBrush s_candleHolderBrush = new ImmutableSolidColorBrush(Color.FromArgb(235, 174, 132, 60));

        /// <summary>
        /// Colors the four Advent candles.
        /// </summary>
        private static readonly IBrush s_candleBrush = new ImmutableSolidColorBrush(Color.FromArgb(245, 181, 49, 57));

        /// <summary>
        /// Shades one side of each candle to give the wax visible depth.
        /// </summary>
        private static readonly IBrush s_candleShadeBrush = new ImmutableSolidColorBrush(Color.FromArgb(170, 118, 31, 42));

        /// <summary>
        /// Colors the top surface of each candle.
        /// </summary>
        private static readonly IBrush s_candleHighlightBrush = new ImmutableSolidColorBrush(Color.FromArgb(230, 239, 136, 129));

        /// <summary>
        /// Colors each candle wick.
        /// </summary>
        private static readonly ImmutablePen s_wickPen = new(new ImmutableSolidColorBrush(Color.FromArgb(245, 51, 42, 36)), 1.7);

        /// <summary>
        /// Colors the warm center of each candle flame.
        /// </summary>
        private static readonly IBrush s_flameBrush = new ImmutableSolidColorBrush(Color.FromArgb(250, 255, 143, 39));

        /// <summary>
        /// Colors the flame's bright inner glow.
        /// </summary>
        private static readonly IBrush s_flameCoreBrush = new ImmutableSolidColorBrush(Color.FromArgb(250, 255, 245, 192));

        /// <summary>
        /// Colors the soft glow around each lit candle.
        /// </summary>
        private static readonly IBrush s_flameGlowBrush = new ImmutableSolidColorBrush(Color.FromArgb(105, 255, 174, 55));

        /// <summary>
        /// Places four candles at separate positions around the wreath.
        /// </summary>
        private static readonly Point[] s_candlePositions =
        [
            new Point(100,  82),
            new Point(260,  82),
            new Point(260, 163),
            new Point(100, 163),
        ];

        /// <summary>
        /// Holds the moving snowflakes.
        /// </summary>
        private readonly SeasonalParticle[] _snowflakes;

        /// <summary>
        /// Supplies the local date used by the Advent wreath.
        /// </summary>
        private readonly TimeProvider _timeProvider;

        /// <summary>
        /// Counts down between sleigh visits.
        /// </summary>
        private double _flightDelaySeconds;

        /// <summary>
        /// Stores the sleigh's horizontal position in logical pixels.
        /// </summary>
        private double _flightX;

        /// <summary>
        /// Stores the sleigh's vertical position in logical pixels.
        /// </summary>
        private double _flightY;

        /// <summary>
        /// Stores the sleigh's horizontal speed in logical pixels per second.
        /// </summary>
        private double _flightSpeed;

        /// <summary>
        /// Drives the illustrated flight's gentle vertical sway.
        /// </summary>
        private double _flightPhase;

        /// <summary>
        /// Sets the current visit's direction to left or right.
        /// </summary>
        private int _flightDirection;

        /// <summary>
        /// Tracks whether the current visit is crossing the window.
        /// </summary>
        private bool _flightActive;

        #endregion

        #region Protected

        /// <inheritdoc/>
        protected override void AdvanceFrame(double seconds)
        {
            foreach (var snowflake in _snowflakes)
            {
                snowflake.Advance(seconds, false);
            }

            AdvanceFlight(seconds);
        }

        /// <inheritdoc/>
        protected override void RenderFrame(DrawingContext context)
        {
            DrawSnow(context);
            DrawSleigh(context);
            DrawAdventWreath(context);
        }

        #endregion

        #region Private

        /// <summary>
        /// Renders both near and distant snowflakes across the whole window.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        private void DrawSnow(DrawingContext context)
        {
            foreach (var snowflake in _snowflakes)
            {
                var center = new Point(snowflake.X * Bounds.Width, snowflake.Y * Bounds.Height);
                var radius = snowflake.Size * (snowflake.Variant == 0 ? 0.5 : 0.27);

                if (snowflake.Variant == 0)
                {
                    context.DrawLine(s_snowPen, new Point(center.X - radius, center.Y), new Point(center.X + radius, center.Y));
                    context.DrawLine(s_snowPen, new Point(center.X, center.Y - radius), new Point(center.X, center.Y + radius));
                }
                else
                {
                    context.DrawEllipse(s_snowBrush, null, center, radius, radius);
                }
            }
        }

        /// <summary>
        /// Advances a sleigh visit and schedules a varied pause after it leaves the window.
        /// </summary>
        /// <param name="seconds">Elapsed animation time.</param>
        private void AdvanceFlight(double seconds)
        {
            if (!_flightActive)
            {
                _flightDelaySeconds -= seconds;

                if (_flightDelaySeconds <= 0 && Bounds.Width > 0 && Bounds.Height > 0)
                {
                    StartFlight();
                }

                return;
            }

            _flightX     += _flightDirection * _flightSpeed * seconds;
            _flightPhase += seconds * 2.7;

            var exitOffset = GetSleighWidth() * 0.5 + 30;

            if ((_flightDirection > 0 && _flightX > Bounds.Width + exitOffset) ||
                (_flightDirection < 0 && _flightX < -exitOffset))
            {
                _flightActive       = false;
                _flightDelaySeconds = 3 + CryptographicRandom.NextDouble() * 8;
            }
        }

        /// <summary>
        /// Samples a new horizontal direction, height and speed for Santa's next pass.
        /// </summary>
        private void StartFlight()
        {
            var entryOffset = GetSleighWidth() * 0.5 + 30;

            _flightDirection = CryptographicRandom.NextBoolean() ? 1 : -1;

            _flightX = _flightDirection > 0 ? -entryOffset : Bounds.Width + entryOffset;
            _flightY = Bounds.Height * (0.10 + CryptographicRandom.NextDouble() * 0.18);

            _flightSpeed = 90 + CryptographicRandom.NextDouble() * 65;
            _flightPhase = CryptographicRandom.NextDouble() * Math.Tau;

            _flightActive = true;
        }

        /// <summary>
        /// Draws the illustrated wreath and places four separate Advent candles on its branches.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        private void DrawAdventWreath(DrawingContext context)
        {
            var scale = Math.Clamp(Math.Min(Bounds.Width / 1050, Bounds.Height / 760), 0.65, 0.9);

            var x = Bounds.Width * 0.5 - 180 * scale;
            var y = Bounds.Height * 0.75 - 120 * scale;

            var image = s_wreathImage.Value;

            using (context.PushTransform(new Matrix(scale, 0, 0, scale, x, y)))
            {
                using (context.PushOpacity(0.6))
                {
                    context.DrawImage(image, new Rect(0, 0, image.PixelSize.Width, image.PixelSize.Height),
                        new Rect(0, 0, 360, 240));
                }

                var litCandles = AdventCalendar.GetLitCandleCount(_timeProvider.GetLocalNow().Date);

                using (context.PushOpacity(0.85))
                {
                    // Draw each candle with a flame if its Advent Sunday has passed.
                    for (int index = 0; index < s_candlePositions.Length; ++index)
                    {
                        DrawCandle(context, s_candlePositions[index], index < litCandles, index);
                    }
                }
            }
        }

        /// <summary>
        /// Draws a candle body and wick, adding an animated flame when lit.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        /// <param name="position">The candle's position on the wreath.</param>
        /// <param name="isLit">Whether this Advent Sunday has passed.</param>
        /// <param name="index">The candle index used to offset flicker.</param>
        private void DrawCandle(DrawingContext context, Point position, bool isLit, int index)
        {
            var top = position.Y - 39;

            context.DrawEllipse(s_candleHolderBrush, null, new Point(position.X, position.Y), 12, 4);

            context.DrawRectangle(s_candleBrush, null, new Rect(position.X - 8, top, 16, 39), 3);
            context.DrawRectangle(s_candleShadeBrush, null, new Rect(position.X - 8, top, 4, 38));

            context.DrawEllipse(s_candleHighlightBrush, null, new Point(position.X, top), 8, 3.5);

            context.DrawLine(s_wickPen, new Point(position.X, top - 5), new Point(position.X, top - 1));

            if (isLit)
            {
                using (context.PushOpacity(0.5))
                {
                    DrawFlame(context, position.X, top - 11, index);
                }
            }
        }

        /// <summary>
        /// Renders a large candle flame whose tip, height and glow visibly flicker.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        /// <param name="x">The wick's horizontal position.</param>
        /// <param name="y">The flame center.</param>
        /// <param name="index">The candle index used to offset flicker.</param>
        private void DrawFlame(DrawingContext context, double x, double y, int index)
        {
            var phase = ElapsedSeconds * 8 + index * 1.9;
            var sway = Math.Sin(phase) * 3 + Math.Sin(phase * 1.6) * 1.3;
            var height = 20 + Math.Sin(phase * 0.8) * 3;

            var flame = new StreamGeometry();

            using (var geometry = flame.Open())
            {
                geometry.BeginFigure(new Point(x, y + 11), true);

                geometry.QuadraticBezierTo(new Point(x - 10, y + 2), new Point(x + sway, y - height));
                geometry.QuadraticBezierTo(new Point(x + 10, y + 2), new Point(x, y + 11));

                geometry.EndFigure(true);
            }

            context.DrawEllipse(s_flameGlowBrush, null, new Point(x + sway * 0.3, y - 1), 14, 21);
            context.DrawGeometry(s_flameBrush, null, flame);
            context.DrawEllipse(s_flameCoreBrush, null, new Point(x + sway * 0.25, y + 5), 3.5, 7);
        }

        /// <summary>
        /// Draws the illustrated Santa, sleigh and reindeer during a visit.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        private void DrawSleigh(DrawingContext context)
        {
            if (!_flightActive)
            {
                return;
            }

            var image = s_sleighImage.Value;
            var width = GetSleighWidth();

            var source = new Rect(16, 72, 1742, 700);
            var height = width * source.Height / source.Width;

            var left = _flightX - width * 0.5;
            var top  = _flightY + Math.Sin(_flightPhase) * 8;

            var mirrorX = _flightDirection > 0 ? left : left + width;

            using (context.PushOpacity(0.65))
            using (context.PushTransform(new Matrix(_flightDirection, 0, 0, 1, mirrorX, top)))
            {
                context.DrawImage(image, source, new Rect(0, 0, width, height));
            }
        }

        /// <summary>
        /// Calculates the sleigh width from the current window size.
        /// </summary>
        /// <returns>The sleigh width in logical pixels.</returns>
        private double GetSleighWidth() => Math.Clamp(Bounds.Width * 0.29, 350, 450);

        /// <summary>
        /// Opens one bundled Christmas illustration for repeated drawing.
        /// </summary>
        /// <param name="fileName">The seasonal asset filename.</param>
        /// <returns>The decoded illustration.</returns>
        private static Bitmap LoadSeasonalImage(string fileName)
        {
            var uri = new Uri($"avares://BlackSharp.HardwareMonitor.UI/Assets/Seasonal/{fileName}");

            using var stream = AssetLoader.Open(uri);

            return new Bitmap(stream);
        }

        #endregion
    }
}
