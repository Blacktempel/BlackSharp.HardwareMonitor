// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Media;

namespace BlackSharp.HardwareMonitor.UI.Animations
{
    /// <summary>
    /// Draws the small geometric accents shared by several event animations.
    /// </summary>
    internal static class SeasonalDrawing
    {
        #region Internal

        /// <summary>
        /// Draws a softly curved heart at the supplied center.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        /// <param name="brush">The heart color.</param>
        /// <param name="x">The horizontal center.</param>
        /// <param name="y">The vertical center.</param>
        /// <param name="size">The drawing size.</param>
        internal static void DrawHeart(DrawingContext context, IBrush brush, double x, double y, double size)
        {
            var heart = new StreamGeometry();

            using (var geometry = heart.Open())
            {
                geometry.BeginFigure(new Point(x, y + size * 0.75), true);

                geometry.CubicBezierTo(new Point(x - size * 1.6, y - size * 0.1),
                    new Point(x - size * 0.95, y - size * 1.1), new Point(x, y - size * 0.4));
                geometry.CubicBezierTo(new Point(x + size * 0.95, y - size * 1.1),
                    new Point(x + size * 1.6, y - size * 0.1), new Point(x, y + size * 0.75));

                geometry.EndFigure(true);
            }

            context.DrawGeometry(brush, null, heart);
        }

        /// <summary>
        /// Draws a four-pointed glint at the supplied center.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        /// <param name="brush">The glint color.</param>
        /// <param name="x">The horizontal center.</param>
        /// <param name="y">The vertical center.</param>
        /// <param name="size">The glint radius.</param>
        internal static void DrawSparkle(DrawingContext context, IBrush brush, double x, double y, double size)
        {
            var sparkle = new StreamGeometry();

            using (var geometry = sparkle.Open())
            {
                geometry.BeginFigure(new Point(x, y - size), true);

                geometry.LineTo(new Point(x + size * 0.22, y - size * 0.22));
                geometry.LineTo(new Point(x + size, y));
                geometry.LineTo(new Point(x + size * 0.22, y + size * 0.22));
                geometry.LineTo(new Point(x, y + size));
                geometry.LineTo(new Point(x - size * 0.22, y + size * 0.22));
                geometry.LineTo(new Point(x - size, y));
                geometry.LineTo(new Point(x - size * 0.22, y - size * 0.22));

                geometry.EndFigure(true);
            }

            context.DrawGeometry(brush, null, sparkle);
        }

        #endregion
    }
}
