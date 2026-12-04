// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using BlackSharp.HardwareMonitor.UI.Utilities;

namespace BlackSharp.HardwareMonitor.UI.Animations
{
    /// <summary>
    /// Schedules a rabbit's appearances and moves each hop along a short ballistic arc.
    /// </summary>
    internal sealed class EasterRabbitMotion
    {
        #region Constructor

        /// <summary>
        /// Starts the first rabbit crossing after a random delay.
        /// </summary>
        internal EasterRabbitMotion()
        {
            _delaySeconds = 0.8 + CryptographicRandom.NextDouble() * 2.5;
        }

        #endregion

        #region Constants

        /// <summary>
        /// Defines the grounded fraction at the start of each hop.
        /// </summary>
        private const double ContactFraction = 0.12;

        #endregion

        #region Fields

        /// <summary>
        /// Counts down until the rabbit enters from either side.
        /// </summary>
        private double _delaySeconds;

        /// <summary>
        /// Tracks elapsed seconds in the current hop.
        /// </summary>
        private double _hopSeconds;

        /// <summary>
        /// Stores the duration of the current hop in seconds.
        /// </summary>
        private double _hopDuration;

        /// <summary>
        /// Stores the peak lift of the current hop in logical pixels.
        /// </summary>
        private double _hopHeight;

        /// <summary>
        /// Stores horizontal travel speed in logical pixels per second.
        /// </summary>
        private double _travelSpeed;

        #endregion

        #region Properties

        /// <summary>
        /// Gets whether a rabbit crossing is in progress.
        /// </summary>
        internal bool IsVisible { get; private set; }

        /// <summary>
        /// Gets the rabbit's horizontal center in logical pixels.
        /// </summary>
        internal double X { get; private set; }

        /// <summary>
        /// Gets the ground line for this crossing in logical pixels.
        /// </summary>
        internal double GroundY { get; private set; }

        /// <summary>
        /// Gets the current vertical displacement above the ground in logical pixels.
        /// </summary>
        internal double Lift { get; private set; }

        /// <summary>
        /// Gets the current hop phase from zero to one.
        /// </summary>
        internal double HopPhase => _hopDuration > 0 ? _hopSeconds / _hopDuration : 0;

        /// <summary>
        /// Gets one for rightward travel or minus one for leftward travel.
        /// </summary>
        internal int Direction { get; private set; }

        /// <summary>
        /// Gets the rabbit's scale factor for this crossing.
        /// </summary>
        internal double Scale { get; private set; }

        #endregion

        #region Internal

        /// <summary>
        /// Advances the rabbit or its randomized pause between appearances.
        /// </summary>
        /// <param name="seconds">Elapsed animation time.</param>
        /// <param name="size">The current window size.</param>
        internal void Advance(double seconds, Size size)
        {
            if (size.Width <= 0 || size.Height <= 0)
            {
                return;
            }

            if (!IsVisible)
            {
                _delaySeconds -= seconds;

                if (_delaySeconds <= 0)
                {
                    BeginAppearance(size);
                }

                return;
            }

            _hopSeconds += seconds;

            if (_hopSeconds >= _hopDuration)
            {
                _hopSeconds %= _hopDuration;
                BeginHop();
            }

            // A parabola has a constant downward acceleration and reaches the ground each cycle.
            var flight = Math.Clamp((HopPhase - ContactFraction) / (1 - ContactFraction), 0, 1);

            Lift = 4 * _hopHeight * flight * (1 - flight);

            X += Direction * _travelSpeed * seconds * (flight > 0 ? 1.1 : 0.22);

            if ((Direction > 0 && X > size.Width + 130) || (Direction < 0 && X < -130))
            {
                IsVisible = false;
                Lift = 0;

                _delaySeconds = 2.5 + CryptographicRandom.NextDouble() * 6.5;
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Samples the entry side, ground track, scale and pace for a new crossing.
        /// </summary>
        /// <param name="size">The current window size.</param>
        private void BeginAppearance(Size size)
        {
            Direction = CryptographicRandom.NextBoolean() ? 1 : -1;
            Scale     = 0.82 + CryptographicRandom.NextDouble() * 0.34;
            GroundY   = size.Height * (0.78 + CryptographicRandom.NextDouble() * 0.15);

            _travelSpeed = 150 + CryptographicRandom.NextDouble() * 90;

            X = Direction > 0 ? -125 : size.Width + 125;

            _hopSeconds = 0;
            IsVisible = true;

            BeginHop();
        }

        /// <summary>
        /// Sets a randomized duration and peak height for the next hop.
        /// </summary>
        private void BeginHop()
        {
            _hopDuration = 0.42 + CryptographicRandom.NextDouble() * 0.16;
            _hopHeight   = 13   + CryptographicRandom.NextDouble() * 16;
        }

        #endregion
    }
}
