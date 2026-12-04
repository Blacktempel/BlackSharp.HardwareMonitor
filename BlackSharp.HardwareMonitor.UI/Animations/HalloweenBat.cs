// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.UI.Utilities;

namespace BlackSharp.HardwareMonitor.UI.Animations
{
    /// <summary>
    /// Tracks one independently steered bat in normalized window coordinates.
    /// </summary>
    internal sealed class HalloweenBat
    {
        #region Constructor

        /// <summary>
        /// Places a bat at a random position with its own flight and wing rhythm.
        /// </summary>
        internal HalloweenBat()
        {
            X           = CryptographicRandom.NextDouble() * 1.2 - 0.1;
            Y           = CryptographicRandom.NextDouble() * 0.55 + 0.08;
            SpeedX      = (CryptographicRandom.NextBoolean() ? -1 : 1) * (0.035 + CryptographicRandom.NextDouble() * 0.055);
            SpeedY      = (CryptographicRandom.NextDouble() - 0.5) * 0.035;
            Size        = 12 + CryptographicRandom.NextDouble() * 15;
            WingPhase   = CryptographicRandom.NextDouble() * Math.Tau;
            WingSpeed   = 7 + CryptographicRandom.NextDouble() * 5;
            TurnDelay   = 0.25 + CryptographicRandom.NextDouble() * 1.3;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the bat's horizontal position relative to the window.
        /// </summary>
        internal double X { get; private set; }

        /// <summary>
        /// Gets the bat's vertical position relative to the window.
        /// </summary>
        internal double Y { get; private set; }

        /// <summary>
        /// Gets the bat's rendered wing span scale.
        /// </summary>
        internal double Size { get; }

        /// <summary>
        /// Gets the current phase of the wing beat.
        /// </summary>
        internal double WingPhase { get; private set; }

        /// <summary>
        /// Gets the wing beats' angular speed.
        /// </summary>
        internal double WingSpeed { get; }

        /// <summary>
        /// Gets the horizontal flight speed.
        /// </summary>
        internal double SpeedX { get; private set; }

        /// <summary>
        /// Gets the vertical flight speed.
        /// </summary>
        internal double SpeedY { get; private set; }

        /// <summary>
        /// Gets the time remaining until the next change of direction.
        /// </summary>
        internal double TurnDelay { get; private set; }

        #endregion

        #region Internal

        /// <summary>
        /// Advances the bat along a gently wandering, randomized path.
        /// </summary>
        /// <param name="seconds">The elapsed animation time.</param>
        internal void Advance(double seconds)
        {
            TurnDelay -= seconds;

            if (TurnDelay <= 0)
            {
                // New steering impulses make each bat drift and turn.
                SpeedX = Math.Clamp(SpeedX + (CryptographicRandom.NextDouble() - 0.5) * 0.065, -0.12, 0.12);
                SpeedY = Math.Clamp(SpeedY + (CryptographicRandom.NextDouble() - 0.5) * 0.055, -0.065, 0.065);

                if (Math.Abs(SpeedX) < 0.025)
                {
                    SpeedX = SpeedX < 0 ? -0.025 : 0.025;
                }

                TurnDelay = 0.3 + CryptographicRandom.NextDouble() * 1.5;
            }

            X         += SpeedX * seconds;
            Y         += SpeedY * seconds;
            WingPhase += WingSpeed * seconds;

            if (X < -0.12)
            {
                X = 1.12;
            }
            else if (X > 1.12)
            {
                X = -0.12;
            }

            if (Y < 0.08 || Y > 0.72)
            {
                Y = Math.Clamp(Y, 0.08, 0.72);
                SpeedY = -SpeedY;
            }
        }

        #endregion
    }
}
