// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using BlackSharp.HardwareMonitor.UI.Animations;

namespace BlackSharp.HardwareMonitor.UI.Controls.Seasonal
{
    /// <summary>
    /// Animates spring petals, freely flying butterflies and a hopping Easter rabbit.
    /// </summary>
    public sealed class EasterAtmosphere : AnimatedAtmosphere
    {
        #region Constructor

        /// <summary>
        /// Creates independent butterflies and spring petals.
        /// </summary>
        public EasterAtmosphere()
        {
            _butterflies = Enumerable.Range(0, 9).Select(_ => new ButterflyFlight()).ToArray();
            _petals      = Enumerable.Range(0, 26).Select(_ => new SeasonalParticle(s_springBrushes.Length)).ToArray();
            _rabbit      = new EasterRabbitMotion();
        }

        #endregion

        #region Fields

        /// <summary>
        /// Supplies seven distinct spring colors for wings and petals.
        /// </summary>
        private static readonly IBrush[] s_springBrushes =
        [
            new ImmutableSolidColorBrush(Color.FromArgb(175, 246, 130, 177)),
            new ImmutableSolidColorBrush(Color.FromArgb(175, 167, 120, 226)),
            new ImmutableSolidColorBrush(Color.FromArgb(175, 255, 205,  86)),
            new ImmutableSolidColorBrush(Color.FromArgb(175, 103, 191, 230)),
            new ImmutableSolidColorBrush(Color.FromArgb(175, 117, 211, 162)),
            new ImmutableSolidColorBrush(Color.FromArgb(175, 250, 154,  92)),
            new ImmutableSolidColorBrush(Color.FromArgb(175, 238, 137, 214)),
        ];

        /// <summary>
        /// Colors butterfly bodies and antennae.
        /// </summary>
        private static readonly IBrush s_butterflyBodyBrush = new ImmutableSolidColorBrush(Color.FromArgb(190, 81, 71, 102));

        /// <summary>
        /// Loads the jumping rabbit pose when the Easter animation is first displayed.
        /// </summary>
        private static readonly Lazy<Bitmap> s_rabbitJumpImage = new(() => LoadRabbitImage("EasterRabbit.png"));

        /// <summary>
        /// Loads the crouched rabbit pose when it is first needed.
        /// </summary>
        private static readonly Lazy<Bitmap> s_rabbitCrouchedImage = new(() => LoadRabbitImage("EasterRabbitCrouched.png"));

        /// <summary>
        /// Selects the visible pixels of the jumping pose from its transparent canvas.
        /// </summary>
        private static readonly Rect s_rabbitJumpSource = new(18, 111, 1225, 991);

        /// <summary>
        /// Selects the visible pixels of the crouched pose from its transparent canvas.
        /// </summary>
        private static readonly Rect s_rabbitCrouchedSource = new(27, 183, 1213, 823);

        /// <summary>
        /// Colors the soft shadow beneath each rabbit hop.
        /// </summary>
        private static readonly IBrush s_rabbitShadowBrush = new ImmutableSolidColorBrush(Color.FromArgb(55, 57, 65, 55));

        /// <summary>
        /// Holds butterflies with individual flight paths.
        /// </summary>
        private readonly ButterflyFlight[] _butterflies;

        /// <summary>
        /// Holds the slowly falling spring petals.
        /// </summary>
        private readonly SeasonalParticle[] _petals;

        /// <summary>
        /// Tracks the rabbit's current route, hop and next appearance.
        /// </summary>
        private readonly EasterRabbitMotion _rabbit;

        #endregion

        #region Protected

        /// <inheritdoc/>
        protected override void AdvanceFrame(double seconds)
        {
            foreach (var butterfly in _butterflies)
            {
                butterfly.Advance(seconds);
            }

            foreach (var petal in _petals)
            {
                petal.Advance(seconds, false);
            }

            _rabbit.Advance(seconds, Bounds.Size);
        }

        /// <inheritdoc/>
        protected override void RenderFrame(DrawingContext context)
        {
            foreach (var petal in _petals)
            {
                context.DrawEllipse(s_springBrushes[petal.Variant], null,
                    new Point(petal.X * Bounds.Width, petal.Y * Bounds.Height),
                    petal.Size * 0.55, petal.Size * 0.3);
            }

            foreach (var butterfly in _butterflies)
            {
                DrawButterfly(context, butterfly);
            }

            DrawRabbit(context);
        }

        #endregion

        #region Private

        /// <summary>
        /// Draws paired wings whose visible width changes with the wing beat.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        /// <param name="butterfly">The butterfly's position, color and flap phase.</param>
        private void DrawButterfly(DrawingContext context, ButterflyFlight butterfly)
        {
            var x = butterfly.X * Bounds.Width;
            var y = butterfly.Y * Bounds.Height;

            var size = butterfly.Size;
            var flap = 0.4 + Math.Abs(Math.Sin(butterfly.Phase)) * 0.6;

            var brush = s_springBrushes[butterfly.Variant];

            context.DrawEllipse(brush, null, new Point(x - size * 0.7, y - size * 0.3), size * flap, size * 0.7);
            context.DrawEllipse(brush, null, new Point(x + size * 0.7, y - size * 0.3), size * flap, size * 0.7);
            context.DrawEllipse(brush, null, new Point(x - size * 0.48, y + size * 0.55), size * flap * 0.55, size * 0.42);
            context.DrawEllipse(brush, null, new Point(x + size * 0.48, y + size * 0.55), size * flap * 0.55, size * 0.42);
            context.DrawEllipse(s_butterflyBodyBrush, null, new Point(x, y + size * 0.12), size * 0.12, size * 0.75);
        }

        /// <summary>
        /// Draws the rabbit at its current hop position.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        private void DrawRabbit(DrawingContext context)
        {
            if (!_rabbit.IsVisible)
            {
                return;
            }

            var width     = Math.Clamp(Bounds.Width / 10, 118, 170) * _rabbit.Scale;
            var poseBlend = Math.Clamp((_rabbit.Lift - 2) / 8, 0, 1);

            var shadowOpacity = 1 - _rabbit.Lift / 55;

            using (context.PushOpacity(0.75))
            {
                using (context.PushOpacity(shadowOpacity))
                {
                    context.DrawEllipse(s_rabbitShadowBrush, null,
                        new Point(_rabbit.X, _rabbit.GroundY + 2), width * 0.29, 4);
                }

                DrawRabbitPose(context, s_rabbitCrouchedImage, s_rabbitCrouchedSource, 1 - poseBlend, width);
                DrawRabbitPose(context, s_rabbitJumpImage, s_rabbitJumpSource, poseBlend, width);
            }
        }

        /// <summary>
        /// Draws the rabbit pose at its current hop position and opacity.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        /// <param name="imageSource">The rabbit pose to draw.</param>
        /// <param name="source">The visible source rectangle inside the transparent image.</param>
        /// <param name="opacity">The pose's contribution to the current frame.</param>
        /// <param name="width">The displayed rabbit width.</param>
        private void DrawRabbitPose(DrawingContext context, Lazy<Bitmap> imageSource, Rect source, double opacity, double width)
        {
            if (opacity <= 0)
            {
                return;
            }

            var height = width * source.Height / source.Width;

            var left = _rabbit.X - width / 2;
            var top  = _rabbit.GroundY - _rabbit.Lift - height;

            var mirrorX = _rabbit.Direction > 0 ? left : left + width;

            using (context.PushOpacity(opacity))
            using (context.PushTransform(new Matrix(_rabbit.Direction, 0, 0, 1, mirrorX, top)))
            {
                context.DrawImage(imageSource.Value, source, new Rect(0, 0, width, height));
            }
        }

        /// <summary>
        /// Opens one bundled rabbit pose for reuse across animation frames.
        /// </summary>
        /// <param name="fileName">The seasonal asset filename.</param>
        /// <returns>The decoded rabbit image.</returns>
        private static Bitmap LoadRabbitImage(string fileName)
        {
            var uri = new Uri($"avares://BlackSharp.HardwareMonitor.UI/Assets/Seasonal/{fileName}");

            using var stream = AssetLoader.Open(uri);

            return new Bitmap(stream);
        }

        #endregion
    }
}
