// SPDX-License-Identifier: MPL-2.0

using Avalonia.Media;
using Avalonia.Media.Immutable;
using BlackSharp.HardwareMonitor.UI.Animations;

namespace BlackSharp.HardwareMonitor.UI.Controls.Seasonal
{
    /// <summary>
    /// Animates colorful rising New Year glints.
    /// </summary>
    public sealed class NewYearAtmosphere : AnimatedAtmosphere
    {
        #region Constructor

        /// <summary>
        /// Creates independently rising glints for the first days of the year.
        /// </summary>
        public NewYearAtmosphere()
        {
            _glints = Enumerable.Range(0, 32).Select(_ => new SeasonalParticle(s_glintBrushes.Length)).ToArray();
        }

        #endregion

        #region Fields

        /// <summary>
        /// Colors the rising glints with distinct warm and cool hues.
        /// </summary>
        private static readonly IBrush[] s_glintBrushes =
        [
            new ImmutableSolidColorBrush(Color.FromArgb(230, 255, 202,  64)),
            new ImmutableSolidColorBrush(Color.FromArgb(230,  65, 176, 255)),
            new ImmutableSolidColorBrush(Color.FromArgb(230, 255, 111, 119)),
            new ImmutableSolidColorBrush(Color.FromArgb(230,  48, 215, 180)),
            new ImmutableSolidColorBrush(Color.FromArgb(230, 190, 112, 255)),
            new ImmutableSolidColorBrush(Color.FromArgb(230, 255, 139,  57)),
            new ImmutableSolidColorBrush(Color.FromArgb(230, 247, 105, 193)),
            new ImmutableSolidColorBrush(Color.FromArgb(230, 173, 229,  66)),
            new ImmutableSolidColorBrush(Color.FromArgb(230, 244, 244, 234)),
        ];

        /// <summary>
        /// Holds the rising glints.
        /// </summary>
        private readonly SeasonalParticle[] _glints;

        #endregion

        #region Protected

        /// <inheritdoc/>
        protected override void AdvanceFrame(double seconds)
        {
            // Advance the position and phase of each rising glint.
            foreach (var glint in _glints)
            {
                glint.Advance(seconds, true);
            }
        }

        /// <inheritdoc/>
        protected override void RenderFrame(DrawingContext context)
        {
            // Draw each glint at its current position with phase-based opacity.
            foreach (var glint in _glints)
            {
                var opacity = 0.72 + Math.Sin(glint.Phase * 2) * 0.22;

                using (context.PushOpacity(opacity))
                {
                    SeasonalDrawing.DrawSparkle(context, s_glintBrushes[glint.Variant],
                        glint.X * Bounds.Width, glint.Y * Bounds.Height, glint.Size * 0.95);
                }
            }
        }

        #endregion
    }
}
