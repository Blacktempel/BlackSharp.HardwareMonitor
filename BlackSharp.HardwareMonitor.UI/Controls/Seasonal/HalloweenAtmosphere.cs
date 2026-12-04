// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using BlackSharp.HardwareMonitor.UI.Animations;
using BlackSharp.HardwareMonitor.UI.Utilities;

namespace BlackSharp.HardwareMonitor.UI.Controls.Seasonal
{
    /// <summary>
    /// Draws drifting Halloween decorations over the main window.
    /// </summary>
    /// <remarks>
    /// The illustrated frame supplies the static scenery. This control adds
    /// wandering bats, floating ghosts, hanging spiders, mist and warm embers.
    /// </remarks>
    public sealed class HalloweenAtmosphere : AnimatedAtmosphere
    {
        #region Constructor

        /// <summary>
        /// Initializes a Halloween atmosphere with randomized particles.
        /// </summary>
        public HalloweenAtmosphere()
        {
            _bats = Enumerable.Range(0, 8)
                .Select(_ => new HalloweenBat())
                .ToArray();

            _embers = new EmberState[28];

            // Sample the starting positions and motion of the embers on both sides of the scene.
            for (int index = 0; index < _embers.Length; ++index)
            {
                _embers[index] = new EmberState(
                    index % 2 == 0 ? CryptographicRandom.NextDouble() * 0.28 : 0.72 + CryptographicRandom.NextDouble() * 0.28,
                    0.68 + CryptographicRandom.NextDouble() * 0.38,
                    0.025 + CryptographicRandom.NextDouble() * 0.055,
                    CryptographicRandom.NextDouble() * Math.Tau);
            }
        }

        #endregion

        #region Fields

        /// <summary>
        /// Colors the flying bat silhouettes against both light and dark themes.
        /// </summary>
        private static readonly IBrush s_batBrush = new ImmutableSolidColorBrush(Color.FromArgb(170, 139, 113, 174));

        /// <summary>
        /// Gives larger bats small candle-colored eyes.
        /// </summary>
        private static readonly IBrush s_batEyeBrush = new ImmutableSolidColorBrush(Color.FromArgb(205, 255, 180, 65));

        /// <summary>
        /// Provides a translucent layer of drifting ground mist.
        /// </summary>
        private static readonly IBrush s_fogBrush = new ImmutableSolidColorBrush(Color.FromArgb(24, 178, 148, 193));

        /// <summary>
        /// Colors small sparks around the illustrated lanterns.
        /// </summary>
        private static readonly IBrush s_emberBrush = new ImmutableSolidColorBrush(Color.FromArgb(180, 255, 173, 72));

        /// <summary>
        /// Gives floating ghosts a soft moonlit silhouette.
        /// </summary>
        private static readonly IBrush s_ghostBrush = new ImmutableSolidColorBrush(Color.FromArgb(105, 214, 202, 231));

        /// <summary>
        /// Shapes the ghosts' faces and the hanging spiders.
        /// </summary>
        private static readonly IBrush s_shadowBrush = new ImmutableSolidColorBrush(Color.FromArgb(155, 42, 34, 56));

        /// <summary>
        /// Draws fine spider silk and legs along the window edges.
        /// </summary>
        private static readonly ImmutablePen s_spiderPen = new(new ImmutableSolidColorBrush(Color.FromArgb(125, 181, 165, 199)), 1);

        /// <summary>
        /// Holds the bats' independent positions and steering state.
        /// </summary>
        private readonly HalloweenBat[] _bats;

        /// <summary>
        /// Holds the drifting embers' initial positions and motion parameters.
        /// </summary>
        private readonly EmberState[] _embers;

        #endregion

        #region Protected

        /// <inheritdoc/>
        protected override void AdvanceFrame(double seconds)
        {
            // Move each bat along its flight path.
            foreach (var bat in _bats)
            {
                bat.Advance(seconds);
            }
        }

        /// <inheritdoc/>
        protected override void RenderFrame(DrawingContext context)
        {
            DrawMist(context);
            DrawEmbers(context);
            DrawGhosts(context);
            DrawSpiders(context);
            DrawBats(context);
        }

        #endregion

        #region Private

        /// <summary>
        /// Renders low-contrast mist near the window's lower edge.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        private void DrawMist(DrawingContext context)
        {
            var width  = Bounds.Width;
            var height = Bounds.Height;

            // Draw each mist band with a separate oscillation and vertical offset.
            for (int index = 0; index < 3; ++index)
            {
                var drift = Math.Sin(ElapsedSeconds * (0.18 + index * 0.05) + index * 2.1) * 55;
                var center = new Point(width * (0.15 + index * 0.35) + drift, height * (0.92 + index * 0.025));

                context.DrawEllipse(s_fogBrush, null, center, width * 0.32, 34 + index * 11);
            }
        }

        /// <summary>
        /// Renders slowly rising sparks around the lanterns and carved pumpkins.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        private void DrawEmbers(DrawingContext context)
        {
            // Draw each ember at its wrapped height with a flickering opacity.
            foreach (var ember in _embers)
            {
                var progress = (ElapsedSeconds * ember.Speed + ember.Phase / Math.Tau) % 0.42;
                var y        = ember.Y - progress;

                if (y < 0.58)
                {
                    y += 0.42;
                }

                var x       = ember.X + Math.Sin(ElapsedSeconds * 0.9 + ember.Phase) * 0.012;
                var opacity = 0.25 + Math.Sin(ElapsedSeconds * 2.1 + ember.Phase) * 0.18;

                using (context.PushOpacity(opacity))
                {
                    context.DrawEllipse(s_emberBrush, null,
                        new Point(x * Bounds.Width, y * Bounds.Height), 1.3, 1.3);
                }
            }
        }

        /// <summary>
        /// Floats three translucent ghosts across the left, center and right of the window.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        private void DrawGhosts(DrawingContext context)
        {
            // Draw one ghost at each window anchor with independent drift.
            for (int index = 0; index < 3; ++index)
            {
                var phase = ElapsedSeconds * (0.42 + index * 0.08) + index * 2.7;

                var xAnchor = index switch
                {
                    0 => 0.115,
                    1 => 0.885,
                    _ => 0.51,
                };

                var yAnchor = index switch
                {
                    0 => 0.33,
                    1 => 0.47,
                    _ => 0.28,
                };

                var x = Bounds.Width * xAnchor + Math.Sin(phase) * 16;
                var y = Bounds.Height * yAnchor + Math.Cos(phase * 0.8) * 23;

                DrawGhost(context, x, y, index == 2 ? 28 : 26 + index * 7);
            }
        }

        /// <summary>
        /// Draws a rounded ghost with a softly rippling lower edge.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        /// <param name="x">The ghost's horizontal center.</param>
        /// <param name="y">The ghost's vertical center.</param>
        /// <param name="size">The ghost's body width.</param>
        private static void DrawGhost(DrawingContext context, double x, double y, double size)
        {
            var body = new StreamGeometry();

            using (var geometry = body.Open())
            {
                geometry.BeginFigure(new Point(x - size * 0.5, y + size * 0.55), true);

                geometry.LineTo(new Point(x - size * 0.5, y - size * 0.16));

                geometry.CubicBezierTo(
                    new Point(x - size * 0.5, y - size * 0.85),
                    new Point(x + size * 0.5, y - size * 0.85),
                    new Point(x + size * 0.5, y - size * 0.16));

                geometry.LineTo(new Point(x + size * 0.5, y + size * 0.55));

                geometry.CubicBezierTo(
                    new Point(x + size * 0.3, y + size * 0.28),
                    new Point(x + size * 0.25, y + size * 0.75),
                    new Point(x, y + size * 0.47));

                geometry.CubicBezierTo(
                    new Point(x - size * 0.25, y + size * 0.75),
                    new Point(x - size * 0.3, y + size * 0.28),
                    new Point(x - size * 0.5, y + size * 0.55));

                geometry.EndFigure(true);
            }

            context.DrawGeometry(s_ghostBrush, null, body);

            context.DrawEllipse(s_shadowBrush, null, new Point(x - size * 0.15, y - size * 0.14), size * 0.055, size * 0.09);
            context.DrawEllipse(s_shadowBrush, null, new Point(x + size * 0.15, y - size * 0.14), size * 0.055, size * 0.09);
            context.DrawEllipse(s_shadowBrush, null, new Point(x, y + size * 0.08), size * 0.05, size * 0.11);
        }

        /// <summary>
        /// Lowers two small spiders from the illustrated webs along the upper edge.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        private void DrawSpiders(DrawingContext context)
        {
            // Draw the silk line, body and legs for each descending spider.
            for (int index = 0; index < 2; ++index)
            {
                var x = Bounds.Width * (index == 0 ? 0.32 : 0.935);
                var y = Bounds.Height * (0.18 + index * 0.07) + Math.Sin(ElapsedSeconds * 0.6 + index * 2.4) * 24;

                var size = 4.5 + index * 1.5;

                context.DrawLine(s_spiderPen, new Point(x, 0), new Point(x, y - size * 2));

                context.DrawEllipse(s_shadowBrush, null, new Point(x, y), size, size * 1.25);
                context.DrawEllipse(s_shadowBrush, null, new Point(x, y - size * 1.5), size * 0.55, size * 0.55);

                // Mirror the legs on the two sides of the spider's body.
                for (int side = -1; side <= 1; side += 2)
                {
                    // Draw two connected segments for each of the four legs on this side.
                    for (int leg = 0; leg < 4; ++leg)
                    {
                        var start = new Point(x + side * size * 0.6, y - size * 0.6 + leg * size * 0.43);
                        var joint = new Point(x + side * size * 1.8, y - size * 1.25 + leg * size * 0.42);
                        var end = new Point(x + side * size * 2.3, y - size * 0.75 + leg * size * 0.6);

                        context.DrawLine(s_spiderPen, start, joint);
                        context.DrawLine(s_spiderPen, joint, end);
                    }
                }
            }
        }

        /// <summary>
        /// Renders the flock moving along independently steered paths.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        private void DrawBats(DrawingContext context)
        {
            // Draw each bat at its current flight position and wing phase.
            for (int index = 0; index < _bats.Length; ++index)
            {
                var bat  = _bats[index];
                var size = bat.Size;

                var x = bat.X * Bounds.Width;
                var y = bat.Y * Bounds.Height + Math.Sin(bat.WingPhase * 0.35) * 5;

                DrawBat(context, s_batBrush, x, y, size, Math.Sin(bat.WingPhase) * 0.28);
            }
        }

        /// <summary>
        /// Draws the bat's head, body and wings for the supplied flap position.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        /// <param name="brush">The flock color.</param>
        /// <param name="x">The bat's horizontal center.</param>
        /// <param name="y">The bat's vertical center.</param>
        /// <param name="size">The bat's rendered scale.</param>
        /// <param name="flap">The current wing displacement.</param>
        private static void DrawBat(DrawingContext context, IBrush brush, double x, double y, double size, double flap)
        {
            var wings = new StreamGeometry();

            using (var geometry = wings.Open())
            {
                DrawWing(geometry, x, y, size, flap, -1);
                DrawWing(geometry, x, y, size, flap,  1);
            }

            context.DrawGeometry(brush, null, wings);

            context.DrawEllipse(brush, null, new Point(x, y + size * 0.06), size * 0.13, size * 0.29);
            context.DrawEllipse(brush, null, new Point(x, y - size * 0.17), size * 0.14, size * 0.15);

            var ears = new StreamGeometry();

            using (var geometry = ears.Open())
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    geometry.BeginFigure(new Point(x + side * size * 0.07, y - size * 0.25), true);

                    geometry.LineTo(new Point(x + side * size * 0.15, y - size * 0.39));
                    geometry.LineTo(new Point(x + side * size * 0.03, y - size * 0.31));

                    geometry.EndFigure(true);
                }
            }

            context.DrawGeometry(brush, null, ears);

            if (size >= 18)
            {
                context.DrawEllipse(s_batEyeBrush, null, new Point(x - size * 0.055, y - size * 0.18), 1.1, 1.1);
                context.DrawEllipse(s_batEyeBrush, null, new Point(x + size * 0.055, y - size * 0.18), 1.1, 1.1);
            }
        }

        /// <summary>
        /// Adds one curved wing with three scallops to a bat silhouette.
        /// </summary>
        /// <param name="geometry">The geometry being assembled.</param>
        /// <param name="x">The bat's horizontal center.</param>
        /// <param name="y">The bat's vertical center.</param>
        /// <param name="size">The bat's rendered scale.</param>
        /// <param name="flap">The current wing displacement.</param>
        /// <param name="side">The wing's horizontal direction.</param>
        private static void DrawWing(StreamGeometryContext geometry, double x, double y, double size, double flap, int side)
        {
            Point P(double dx, double dy) => new(x + dx * size * side, y + dy * size);

            geometry.BeginFigure(P(0.08, -0.08), true);

            geometry.CubicBezierTo(P(0.35, -0.27), P(0.73, -0.50 + flap), P(1.00, -0.40 + flap));
            geometry.CubicBezierTo(P(0.90, -0.22 + flap), P(0.82, -0.14 + flap), P(0.79, 0.03 + flap));
            geometry.CubicBezierTo(P(0.70, -0.06 + flap), P(0.57, -0.04), P(0.51, 0.17));
            geometry.CubicBezierTo(P(0.41, 0.05), P(0.30, 0.06), P(0.23, 0.23));

            geometry.LineTo(P(0.09, 0.13));

            geometry.EndFigure(true);
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Stores the position and motion parameters of one rising ember.
        /// </summary>
        private readonly struct EmberState
        {
            #region Constructor

            /// <summary>
            /// Initializes an ember's position and motion.
            /// </summary>
            /// <param name="x">The horizontal position relative to the window.</param>
            /// <param name="y">The vertical starting position relative to the window.</param>
            /// <param name="speed">The upward motion per second.</param>
            /// <param name="phase">The phase of the ember's brightness and drift.</param>
            public EmberState(double x, double y, double speed, double phase)
            {
                X     = x;
                Y     = y;
                Speed = speed;
                Phase = phase;
            }

            #endregion

            #region Properties

            /// <summary>
            /// Gets the horizontal position relative to the window.
            /// </summary>
            public double X { get; }

            /// <summary>
            /// Gets the vertical starting position relative to the window.
            /// </summary>
            public double Y { get; }

            /// <summary>
            /// Gets the upward motion per second.
            /// </summary>
            public double Speed { get; }

            /// <summary>
            /// Gets the phase of the ember's brightness and drift.
            /// </summary>
            public double Phase { get; }

            #endregion
        }

        #endregion
    }
}
