// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using BlackSharp.HardwareMonitor.UI.Animations;

namespace BlackSharp.HardwareMonitor.UI.Controls.Seasonal
{
    /// <summary>
    /// Animates colorful confetti and evolving firework bursts for New Year's Eve.
    /// </summary>
    public sealed class NewYearsEveAtmosphere : AnimatedAtmosphere
    {
        #region Constructor

        /// <summary>
        /// Creates staggered fireworks and independently drifting confetti.
        /// </summary>
        public NewYearsEveAtmosphere()
        {
            _confetti  = Enumerable.Range(0, 52).Select(_ => new SeasonalParticle(s_confettiBrushes.Length)).ToArray();
            _fireworks = [new FireworkBurst(0), new FireworkBurst(0.85), new FireworkBurst(1.7)];
        }

        #endregion

        #region Fields

        /// <summary>
        /// Supplies eight festive confetti colors.
        /// </summary>
        private static readonly IBrush[] s_confettiBrushes =
        [
            new ImmutableSolidColorBrush(Color.FromArgb(205, 255, 207,  88)),
            new ImmutableSolidColorBrush(Color.FromArgb(205, 102, 191, 251)),
            new ImmutableSolidColorBrush(Color.FromArgb(205, 250, 111, 149)),
            new ImmutableSolidColorBrush(Color.FromArgb(205, 180, 143, 252)),
            new ImmutableSolidColorBrush(Color.FromArgb(205, 100, 228, 182)),
            new ImmutableSolidColorBrush(Color.FromArgb(205, 255, 146,  80)),
            new ImmutableSolidColorBrush(Color.FromArgb(205, 250, 251, 251)),
            new ImmutableSolidColorBrush(Color.FromArgb(205, 255, 119, 218)),
        ];

        /// <summary>
        /// Holds the falling confetti pieces.
        /// </summary>
        private readonly SeasonalParticle[] _confetti;

        /// <summary>
        /// Holds fireworks in different launch phases.
        /// </summary>
        private readonly FireworkBurst[] _fireworks;

        #endregion

        #region Protected

        /// <inheritdoc/>
        protected override void AdvanceFrame(double seconds)
        {
            foreach (var piece in _confetti)
            {
                piece.Advance(seconds, false);
            }

            foreach (var firework in _fireworks)
            {
                firework.Advance(seconds);
            }
        }

        /// <inheritdoc/>
        protected override void RenderFrame(DrawingContext context)
        {
            foreach (var firework in _fireworks)
            {
                firework.Render(context, Bounds.Size);
            }

            // Draw the confetti ribbons.
            foreach (var piece in _confetti)
            {
                var x = piece.X * Bounds.Width;
                var y = piece.Y * Bounds.Height;

                var brush = s_confettiBrushes[piece.Variant];

                if (piece.Variant % 3 == 0)
                {
                    context.DrawEllipse(brush, null, new Point(x, y), piece.Size * 0.43, piece.Size * 0.43);
                }
                else
                {
                    context.DrawRectangle(brush, null, new Rect(x, y, piece.Size * 0.6, piece.Size * 1.2));
                }
            }
        }

        #endregion
    }
}
