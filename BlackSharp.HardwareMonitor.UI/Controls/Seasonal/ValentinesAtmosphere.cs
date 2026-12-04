// SPDX-License-Identifier: MPL-2.0

using Avalonia.Media;
using Avalonia.Media.Immutable;
using BlackSharp.HardwareMonitor.UI.Animations;

namespace BlackSharp.HardwareMonitor.UI.Controls.Seasonal
{
    /// <summary>
    /// Animates floating hearts and glints around the Valentine's Day scene.
    /// </summary>
    public sealed class ValentinesAtmosphere : AnimatedAtmosphere
    {
        #region Constructor

        /// <summary>
        /// Creates independent heart and glint particles.
        /// </summary>
        public ValentinesAtmosphere()
        {
            _particles = Enumerable.Range(0, 24).Select(_ => new SeasonalParticle(s_heartBrushes.Length)).ToArray();
        }

        #endregion

        #region Fields

        /// <summary>
        /// Colors the floating Valentine's Day accents.
        /// </summary>
        private static readonly IBrush[] s_heartBrushes =
        [
            new ImmutableSolidColorBrush(Color.FromArgb(155, 239,  88, 137)),
            new ImmutableSolidColorBrush(Color.FromArgb(145, 255, 139, 167)),
            new ImmutableSolidColorBrush(Color.FromArgb(150, 191,  63, 113)),
        ];

        /// <summary>
        /// Holds the drifting hearts and glints.
        /// </summary>
        private readonly SeasonalParticle[] _particles;

        #endregion

        #region Protected

        /// <inheritdoc/>
        protected override void AdvanceFrame(double seconds)
        {
            foreach (var particle in _particles)
            {
                particle.Advance(seconds, true);
            }
        }

        /// <inheritdoc/>
        protected override void RenderFrame(DrawingContext context)
        {
            // Draw the floating hearts and glints.
            for (int index = 0; index < _particles.Length; ++index)
            {
                var particle = _particles[index];

                var x = particle.X * Bounds.Width;
                var y = particle.Y * Bounds.Height;

                var brush = s_heartBrushes[particle.Variant];

                if (index < 15)
                {
                    SeasonalDrawing.DrawHeart(context, brush, x, y, particle.Size);
                }
                else
                {
                    SeasonalDrawing.DrawSparkle(context, brush, x, y, particle.Size * 0.45);
                }
            }
        }

        #endregion
    }
}
