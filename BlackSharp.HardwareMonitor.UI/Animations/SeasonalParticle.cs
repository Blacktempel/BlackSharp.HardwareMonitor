// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.UI.Utilities;

namespace BlackSharp.HardwareMonitor.UI.Animations
{
    /// <summary>
    /// Tracks one drifting decoration in normalized window coordinates.
    /// </summary>
    internal sealed class SeasonalParticle
    {
        #region Constructor

        /// <summary>
        /// Initializes a particle with a random position, speed, size, and appearance.
        /// </summary>
        /// <param name="variantCount">Number of colors or shapes available to the decoration.</param>
        internal SeasonalParticle(int variantCount)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(variantCount);

            X       = CryptographicRandom.NextDouble();
            Y       = CryptographicRandom.NextDouble();

            Speed   = 0.018 + CryptographicRandom.NextDouble() * 0.055;
            Size    = 2.5 + CryptographicRandom.NextDouble() * 5.5;
            Phase   = CryptographicRandom.NextDouble() * Math.Tau;
            Variant = (int)(CryptographicRandom.NextDouble() * variantCount);
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the horizontal position relative to the window.
        /// </summary>
        internal double X { get; private set; }

        /// <summary>
        /// Gets the vertical position relative to the window.
        /// </summary>
        internal double Y { get; private set; }

        /// <summary>
        /// Gets the particle's normalized travel speed.
        /// </summary>
        internal double Speed { get; }

        /// <summary>
        /// Gets the particle's drawing size in logical pixels.
        /// </summary>
        internal double Size { get; }

        /// <summary>
        /// Gets the phase used for sway and brightness.
        /// </summary>
        internal double Phase { get; private set; }

        /// <summary>
        /// Gets a small palette and shape variant.
        /// </summary>
        internal int Variant { get; }

        #endregion

        #region Internal

        /// <summary>
        /// Moves the decoration vertically with a gentle horizontal sway.
        /// </summary>
        /// <param name="seconds">Elapsed animation time.</param>
        /// <param name="rises">Whether the decoration travels toward the top edge.</param>
        internal void Advance(double seconds, bool rises)
        {
            var direction = rises ? -1 : 1;

            Y += direction * Speed * seconds;
            X += Math.Sin(Phase) * seconds * 0.004;

            Phase += seconds * (0.8 + Variant * 0.25);

            if (Y < -0.08)
            {
                Y = 1.08;
            }
            else if (Y > 1.08)
            {
                Y = -0.08;
            }

            if (X < -0.05)
            {
                X = 1.05;
            }
            else if (X > 1.05)
            {
                X = -0.05;
            }
        }

        #endregion
    }
}
