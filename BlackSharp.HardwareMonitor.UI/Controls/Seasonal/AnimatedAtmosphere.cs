// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using System.Diagnostics;

namespace BlackSharp.HardwareMonitor.UI.Controls.Seasonal
{
    /// <summary>
    /// Drives the frame clock and clipping shared by the event-specific atmospheric controls.
    /// </summary>
    public abstract class AnimatedAtmosphere : Control
    {
        #region Constructor

        /// <summary>
        /// Registers the animation toggle as a rendering-affecting property.
        /// </summary>
        static AnimatedAtmosphere()
        {
            AffectsRender<AnimatedAtmosphere>(IsAnimatedProperty);
        }

        /// <summary>
        /// Prepares the frame timer for activation when the control becomes visible.
        /// </summary>
        protected AnimatedAtmosphere()
        {
            _frameTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(33)
            };

            _frameTimer.Tick += OnFrameTimerTick;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Measures the time between successive frames.
        /// </summary>
        private readonly Stopwatch _clock = new();

        /// <summary>
        /// Requests frames for an active decoration.
        /// </summary>
        private readonly DispatcherTimer _frameTimer;

        /// <summary>
        /// Tracks attachment to a visual tree.
        /// </summary>
        private bool _attached;

        /// <summary>
        /// Stores the previous frame timestamp.
        /// </summary>
        private double _lastFrameSeconds;

        #endregion

        #region Avalonia Properties

        /// <summary>
        /// Defines whether the seasonal decoration moves.
        /// </summary>
        public static readonly StyledProperty<bool> IsAnimatedProperty =
            AvaloniaProperty.Register<AnimatedAtmosphere, bool>(nameof(IsAnimated), true);

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets whether the seasonal decoration moves.
        /// </summary>
        public bool IsAnimated
        {
            get => GetValue(IsAnimatedProperty);
            set => SetValue(IsAnimatedProperty, value);
        }

        /// <summary>
        /// Gets elapsed animation time, in seconds, across visible intervals.
        /// </summary>
        protected double ElapsedSeconds { get; private set; }

        #endregion

        #region Public

        /// <inheritdoc/>
        public override void Render(DrawingContext context)
        {
            base.Render(context);

            if (!IsAnimated || Bounds.Width <= 0 || Bounds.Height <= 0)
            {
                return;
            }

            using (context.PushClip(new Rect(Bounds.Size)))
            {
                RenderFrame(context);
            }
        }

        #endregion

        #region Protected

        /// <inheritdoc/>
        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);

            _attached = true;
            UpdateAnimationState();
        }

        /// <inheritdoc/>
        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _attached = false;

            _frameTimer.Stop();
            _clock.Stop();

            base.OnDetachedFromVisualTree(e);
        }

        /// <inheritdoc/>
        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == IsAnimatedProperty || change.Property == IsVisibleProperty)
            {
                UpdateAnimationState();
            }
        }

        /// <summary>
        /// Advances the event-specific animation by one frame.
        /// </summary>
        /// <param name="seconds">The elapsed time since the previous frame.</param>
        protected abstract void AdvanceFrame(double seconds);

        /// <summary>
        /// Draws the event-specific animation.
        /// </summary>
        /// <param name="context">The active drawing context.</param>
        protected abstract void RenderFrame(DrawingContext context);

        #endregion

        #region Internal

        /// <summary>
        /// Advances the animation clock and updates the decoration for one frame.
        /// </summary>
        /// <param name="seconds">The elapsed time in seconds.</param>
        internal void AdvanceAnimation(double seconds)
        {
            ElapsedSeconds += seconds;

            AdvanceFrame(seconds);
            InvalidateVisual();
        }

        #endregion

        #region Private

        /// <summary>
        /// Starts or pauses frame production according to visibility and user preferences.
        /// </summary>
        private void UpdateAnimationState()
        {
            if (_frameTimer == null)
            {
                return;
            }

            // The designer renders a static frame and does not need a running frame clock.
            if (_attached && IsVisible && IsAnimated && !Design.IsDesignMode)
            {
                if (!_frameTimer.IsEnabled)
                {
                    _lastFrameSeconds = 0;

                    _clock.Restart();
                    _frameTimer.Start();
                }
            }
            else
            {
                _frameTimer.Stop();
                _clock.Stop();
            }

            InvalidateVisual();
        }

        /// <summary>
        /// Advances the active decoration and requests its next frame.
        /// </summary>
        /// <param name="sender">The frame timer.</param>
        /// <param name="e">The elapsed event data.</param>
        private void OnFrameTimerTick(object sender, EventArgs e)
        {
            var now     = _clock.Elapsed.TotalSeconds;
            var seconds = Math.Clamp(now - _lastFrameSeconds, 0, 0.1);

            _lastFrameSeconds = now;

            AdvanceAnimation(seconds);
        }

        #endregion
    }
}
