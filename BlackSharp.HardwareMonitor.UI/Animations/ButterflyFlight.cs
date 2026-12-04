// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.UI.Utilities;

namespace BlackSharp.HardwareMonitor.UI.Animations
{
    /// <summary>
    /// Steers one butterfly through the window with smooth, changing flight directions.
    /// </summary>
    internal sealed class ButterflyFlight
    {
        #region Constructor

        /// <summary>
        /// Initializes a butterfly with a random position, flight path, and appearance.
        /// </summary>
        internal ButterflyFlight()
        {
            X = 0.08 + CryptographicRandom.NextDouble() * 0.84;
            Y = 0.12 + CryptographicRandom.NextDouble() * 0.65;

            Heading       = CryptographicRandom.NextDouble() * Math.Tau;
            TargetHeading = Heading;
            Speed         = 0.025 + CryptographicRandom.NextDouble() * 0.025;
            Size          = 5.5 + CryptographicRandom.NextDouble() * 3.5;
            Phase         = CryptographicRandom.NextDouble() * Math.Tau;
            Variant       = (int)(CryptographicRandom.NextDouble() * 7);

            _turnInSeconds = 0.5 + CryptographicRandom.NextDouble() * 2;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Counts down to the next gentle course change.
        /// </summary>
        private double _turnInSeconds;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the normalized horizontal position.
        /// </summary>
        internal double X { get; private set; }

        /// <summary>
        /// Gets the normalized vertical position.
        /// </summary>
        internal double Y { get; private set; }

        /// <summary>
        /// Gets the current direction in radians.
        /// </summary>
        internal double Heading { get; private set; }

        /// <summary>
        /// Gets the direction this butterfly is turning toward.
        /// </summary>
        internal double TargetHeading { get; private set; }

        /// <summary>
        /// Gets the flight speed in window lengths per second.
        /// </summary>
        internal double Speed { get; }

        /// <summary>
        /// Gets the drawing size in logical pixels.
        /// </summary>
        internal double Size { get; }

        /// <summary>
        /// Gets the animated wing-beat phase.
        /// </summary>
        internal double Phase { get; private set; }

        /// <summary>
        /// Gets the wing color variant.
        /// </summary>
        internal int Variant { get; }

        #endregion

        #region Internal

        /// <summary>
        /// Advances the butterfly, turns it toward new headings and reflects it at window edges.
        /// </summary>
        /// <param name="seconds">Elapsed animation time.</param>
        internal void Advance(double seconds)
        {
            _turnInSeconds -= seconds;

            if (_turnInSeconds <= 0)
            {
                TargetHeading += (CryptographicRandom.NextDouble() - 0.5) * 1.8;

                _turnInSeconds = 0.8 + CryptographicRandom.NextDouble() * 2.2;
            }

            var delta = Math.Atan2(Math.Sin(TargetHeading - Heading), Math.Cos(TargetHeading - Heading));

            Heading += Math.Clamp(delta, -seconds * 0.8, seconds * 0.8);

            X += Math.Cos(Heading) * Speed * seconds;
            Y += Math.Sin(Heading) * Speed * seconds;

            Phase += seconds * 6.5;

            if (X < 0.03 || X > 0.97)
            {
                X = Math.Clamp(X, 0.03, 0.97);

                Heading = Math.PI - Heading;
                TargetHeading = Heading;
            }

            if (Y < 0.08 || Y > 0.86)
            {
                Y = Math.Clamp(Y, 0.08, 0.86);

                Heading = -Heading;
                TargetHeading = Heading;
            }
        }

        #endregion
    }
}
