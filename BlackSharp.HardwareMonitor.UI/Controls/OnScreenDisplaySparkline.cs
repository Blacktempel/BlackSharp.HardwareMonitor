// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using BlackSharp.HardwareMonitoring.Client.History;

namespace BlackSharp.HardwareMonitor.UI.Controls
{
    /// <summary>
    /// Draws a compact, axis-free graph of recent sensor values.
    /// </summary>
    public sealed class OnScreenDisplaySparkline : Control
    {
        #region Constructor

        /// <summary>
        /// Registers property changes that redraw the graph.
        /// </summary>
        static OnScreenDisplaySparkline()
        {
            AffectsRender<OnScreenDisplaySparkline>(SamplesProperty, HistoryDurationProperty, StrokeProperty);
        }

        #endregion

        #region AXAML Properties

        /// <summary>
        /// Identifies the sensor history rendered by this control.
        /// </summary>
        public static readonly StyledProperty<IReadOnlyList<SensorHistorySample>> SamplesProperty =
            AvaloniaProperty.Register<OnScreenDisplaySparkline, IReadOnlyList<SensorHistorySample>>(nameof(Samples));

        /// <summary>
        /// Identifies the time span represented by the graph.
        /// </summary>
        public static readonly StyledProperty<TimeSpan> HistoryDurationProperty =
            AvaloniaProperty.Register<OnScreenDisplaySparkline, TimeSpan>(nameof(HistoryDuration), TimeSpan.FromMinutes(1));

        /// <summary>
        /// Identifies the brush used for graph segments.
        /// </summary>
        public static readonly StyledProperty<IBrush> StrokeProperty =
            AvaloniaProperty.Register<OnScreenDisplaySparkline, IBrush>(nameof(Stroke), Brushes.DeepSkyBlue);

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the sensor samples to draw.
        /// </summary>
        public IReadOnlyList<SensorHistorySample> Samples
        {
            get => GetValue(SamplesProperty);
            set => SetValue(SamplesProperty, value);
        }

        /// <summary>
        /// Gets or sets the time span represented by the graph.
        /// </summary>
        public TimeSpan HistoryDuration
        {
            get => GetValue(HistoryDurationProperty);
            set => SetValue(HistoryDurationProperty, value);
        }

        /// <summary>
        /// Gets or sets the brush used for graph segments.
        /// </summary>
        public IBrush Stroke
        {
            get => GetValue(StrokeProperty);
            set => SetValue(StrokeProperty, value);
        }

        #endregion

        #region Public

        /// <inheritdoc/>
        public override void Render(DrawingContext context)
        {
            base.Render(context);

            if (Samples == null || Samples.Count < 2 || Bounds.Width <= 0 || Bounds.Height <= 0 || HistoryDuration <= TimeSpan.Zero)
            {
                return;
            }

            var nowUtc   = Design.IsDesignMode ? Samples[Samples.Count - 1].TimestampUtc : DateTime.UtcNow;
            var startUtc = nowUtc - HistoryDuration;

            var minimum = double.PositiveInfinity;
            var maximum = double.NegativeInfinity;

            var firstVisibleIndex = Samples.Count;

            // Find the visible samples and their finite value range.
            for (var index = Samples.Count - 1; index >= 0; --index)
            {
                var sample = Samples[index];

                if (sample.TimestampUtc < startUtc)
                {
                    break;
                }

                firstVisibleIndex = index;

                if (!double.IsFinite(sample.Value))
                {
                    continue;
                }

                minimum = Math.Min(minimum, sample.Value);
                maximum = Math.Max(maximum, sample.Value);
            }

            if (!double.IsFinite(minimum))
            {
                return;
            }

            var range = Math.Max(maximum - minimum, 0.000001);
            var pen = new Pen(Stroke ?? Brushes.DeepSkyBlue, 1.5);

            Point? previous = null;

            // Draw chronological samples and break the line at missing readings.
            for (var index = firstVisibleIndex; index < Samples.Count; ++index)
            {
                var sample = Samples[index];

                if (!double.IsFinite(sample.Value))
                {
                    previous = null;
                    continue;
                }

                var x = Bounds.Width - (nowUtc - sample.TimestampUtc).TotalSeconds / HistoryDuration.TotalSeconds * Bounds.Width;
                var y = Bounds.Height - ((sample.Value - minimum) / range * Bounds.Height);

                var current = new Point(x, y);

                if (previous.HasValue)
                {
                    context.DrawLine(pen, previous.Value, current);
                }

                previous = current;
            }
        }

        #endregion
    }
}
