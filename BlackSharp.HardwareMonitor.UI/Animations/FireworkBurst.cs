// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using BlackSharp.HardwareMonitor.UI.Utilities;

namespace BlackSharp.HardwareMonitor.UI.Animations
{
    /// <summary>
    /// Animates one ascending firework and its gravity-driven, fading spark burst.
    /// </summary>
    internal sealed class FireworkBurst
    {
        #region Constructor

        /// <summary>
        /// Schedules a firework with an initial delay to stagger several bursts.
        /// </summary>
        /// <param name="delaySeconds">Seconds before the first launch.</param>
        internal FireworkBurst(double delaySeconds)
        {
            _delaySeconds = delaySeconds;
            _sparks = new Spark[48];

            _x = 0.12 + CryptographicRandom.NextDouble() * 0.76;
            _y = 1.05;

            _targetY = 0.12 + CryptographicRandom.NextDouble() * 0.25;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Supplies eight saturated colors for distinct bursts.
        /// </summary>
        private static readonly ImmutableSolidColorBrush[] s_sparkBrushes =
        [
            new ImmutableSolidColorBrush(Color.FromRgb(255, 209,  93)),
            new ImmutableSolidColorBrush(Color.FromRgb(100, 190, 250)),
            new ImmutableSolidColorBrush(Color.FromRgb(250, 111, 146)),
            new ImmutableSolidColorBrush(Color.FromRgb(176, 142, 255)),
            new ImmutableSolidColorBrush(Color.FromRgb(103, 226, 186)),
            new ImmutableSolidColorBrush(Color.FromRgb(255, 142,  83)),
            new ImmutableSolidColorBrush(Color.FromRgb(244, 245, 250)),
            new ImmutableSolidColorBrush(Color.FromRgb(255, 125, 218)),
        ];

        /// <summary>
        /// Provides a pen for spark trails in each burst color.
        /// </summary>
        private static readonly ImmutablePen[] s_sparkPens = s_sparkBrushes.Select(brush => new ImmutablePen(brush, 1.5)).ToArray();

        /// <summary>
        /// Draws the bright trail behind an ascending rocket.
        /// </summary>
        private static readonly ImmutablePen s_rocketPen = new(s_sparkBrushes[0], 2);

        /// <summary>
        /// Stores the sparks produced when the rocket reaches its apex.
        /// </summary>
        private readonly Spark[] _sparks;

        /// <summary>
        /// Counts down until the next launch.
        /// </summary>
        private double _delaySeconds;

        /// <summary>
        /// Tracks the elapsed burst time used for fading.
        /// </summary>
        private double _burstSeconds;

        /// <summary>
        /// Stores the rocket's normalized horizontal position.
        /// </summary>
        private double _x;

        /// <summary>
        /// Stores the rocket's normalized vertical position.
        /// </summary>
        private double _y;

        /// <summary>
        /// Stores the normalized burst height.
        /// </summary>
        private double _targetY;

        /// <summary>
        /// Indicates whether the rocket has burst into sparks.
        /// </summary>
        private bool _exploded;

        #endregion

        #region Internal

        /// <summary>
        /// Advances the ascending rocket or every falling spark.
        /// </summary>
        /// <param name="seconds">Elapsed animation time.</param>
        internal void Advance(double seconds)
        {
            if (_delaySeconds > 0)
            {
                _delaySeconds -= seconds;
                return;
            }

            if (!_exploded)
            {
                _y -= seconds * 0.53;

                if (_y <= _targetY)
                {
                    Explode();
                }

                return;
            }

            _burstSeconds += seconds;

            foreach (var spark in _sparks)
            {
                spark.Advance(seconds);
            }

            if (_burstSeconds >= 2.1)
            {
                Reset();
            }
        }

        /// <summary>
        /// Draws a rocket trail or the evolving spark cloud.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        /// <param name="size">The current window size.</param>
        internal void Render(DrawingContext context, Size size)
        {
            if (_delaySeconds > 0)
            {
                return;
            }

            if (!_exploded)
            {
                var rocketX = _x * size.Width;
                var rocketY = _y * size.Height;

                context.DrawLine(s_rocketPen, new Point(rocketX, rocketY + 21), new Point(rocketX, rocketY + 3));

                context.DrawEllipse(s_sparkBrushes[6], null, new Point(rocketX, rocketY), 3, 3);

                return;
            }

            foreach (var spark in _sparks)
            {
                var opacity = Math.Pow(Math.Max(0, 1 - spark.Age / spark.Lifetime), 1.6);

                if (opacity <= 0)
                {
                    continue;
                }

                var brush = s_sparkBrushes[spark.Variant];

                var x = spark.X * size.Width;
                var y = spark.Y * size.Height;

                using (context.PushOpacity(opacity))
                {
                    // Short trailing segments and falling sparks make the burst evolve after expansion.
                    context.DrawLine(s_sparkPens[spark.Variant],
                        new Point(spark.PreviousX * size.Width, spark.PreviousY * size.Height),
                        new Point(x, y));

                    context.DrawEllipse(brush, null, new Point(x, y), 1.8, 1.8);
                }
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Distributes sparks with varied angles, velocities, colors and lifetimes.
        /// </summary>
        private void Explode()
        {
            _exploded = true;
            _burstSeconds = 0;

            for (int index = 0; index < _sparks.Length; ++index)
            {
                var angle = index * Math.Tau / _sparks.Length + (CryptographicRandom.NextDouble() - 0.5) * 0.16;
                var speed = 0.09 + CryptographicRandom.NextDouble() * 0.14;

                _sparks[index] = new Spark(_x, _y,
                    Math.Cos(angle) * speed,
                    Math.Sin(angle) * speed,
                    1.2 + CryptographicRandom.NextDouble() * 0.9,
                    (int)(CryptographicRandom.NextDouble() * s_sparkBrushes.Length));
            }
        }

        /// <summary>
        /// Samples a new launch point after the previous sparks have faded.
        /// </summary>
        private void Reset()
        {
            _delaySeconds = 0.45 + CryptographicRandom.NextDouble() * 1.3;

            _x = 0.12 + CryptographicRandom.NextDouble() * 0.76;
            _y = 1.05;

            _targetY = 0.12 + CryptographicRandom.NextDouble() * 0.25;
            _exploded = false;
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Carries one firework spark through its ballistic path.
        /// </summary>
        private sealed class Spark
        {
            #region Constructor

            /// <summary>
            /// Creates a spark at the burst origin with its own velocity and lifetime.
            /// </summary>
            /// <param name="x">The starting horizontal position.</param>
            /// <param name="y">The starting vertical position.</param>
            /// <param name="velocityX">Horizontal velocity.</param>
            /// <param name="velocityY">Vertical velocity.</param>
            /// <param name="lifetime">The visible duration.</param>
            /// <param name="variant">The color index.</param>
            internal Spark(double x, double y, double velocityX, double velocityY, double lifetime, int variant)
            {
                X = PreviousX = x;
                Y = PreviousY = y;

                VelocityX = velocityX;
                VelocityY = velocityY;
                Lifetime  = lifetime;
                Variant   = variant;
            }

            #endregion

            #region Properties

            /// <summary>
            /// Gets the current horizontal position.
            /// </summary>
            internal double X { get; private set; }

            /// <summary>
            /// Gets the current vertical position.
            /// </summary>
            internal double Y { get; private set; }

            /// <summary>
            /// Gets the previous horizontal position for the visible trail.
            /// </summary>
            internal double PreviousX { get; private set; }

            /// <summary>
            /// Gets the previous vertical position for the visible trail.
            /// </summary>
            internal double PreviousY { get; private set; }

            /// <summary>
            /// Gets the horizontal velocity.
            /// </summary>
            internal double VelocityX { get; }

            /// <summary>
            /// Gets the gravity-adjusted vertical velocity.
            /// </summary>
            internal double VelocityY { get; private set; }

            /// <summary>
            /// Gets the visible lifetime.
            /// </summary>
            internal double Lifetime { get; }

            /// <summary>
            /// Gets elapsed time since the burst.
            /// </summary>
            internal double Age { get; private set; }

            /// <summary>
            /// Gets the color variant.
            /// </summary>
            internal int Variant { get; }

            #endregion

            #region Internal

            /// <summary>
            /// Advances the spark and preserves its previous point for the trail.
            /// </summary>
            /// <param name="seconds">Elapsed animation time.</param>
            internal void Advance(double seconds)
            {
                PreviousX = X;
                PreviousY = Y;

                X += VelocityX * seconds;
                Y += VelocityY * seconds;

                VelocityY += 0.12 * seconds;
                Age       += seconds;
            }

            #endregion
        }

        #endregion
    }
}
