// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Avalonia.Threading;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Controls;
using BlackSharp.HardwareMonitor.UI.Data;
using BlackSharp.HardwareMonitor.UI.Services;
using BlackSharp.HardwareMonitoring.Client.History;
using ScottPlot;
using System.ComponentModel;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Views
{
    /// <summary>
    /// Displays live or recorded observations for selected sensors in one connection.
    /// </summary>
    public sealed partial class SensorHistoryWindow : HardwareMonitorWindow
    {
        #region Constructor

        /// <summary>
        /// Initializes the window, refresh timer, and input handlers.
        /// </summary>
        public SensorHistoryWindow()
        {
            InitializeComponent();

            HistoryPlot.Plot.HideLegend();

            _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _refreshTimer.Tick += OnRefreshTimerTick;

            // ScottPlot handles wheel input itself, so observe even handled routed events.
            HistoryPlot.AddHandler(InputElement.PointerWheelChangedEvent, OnPlotPointerWheelChanged, RoutingStrategies.Bubble, true);

            HistoryPlot.PointerPressed    += OnPlotPointerPressed;
            HistoryPlot.PointerMoved      += OnPlotPointerMoved;
            HistoryPlot.PointerReleased   += OnPlotPointerReleased;
            HistoryPlot.InteractionFailed += OnPlotInteractionFailed;

            Opened += OnOpened;
            Closed += OnClosed;
        }

        /// <summary>
        /// Initializes the sensor-history view model, window title, and plot axes.
        /// </summary>
        /// <param name="session">The owning connection or imported capture.</param>
        /// <param name="sensor">The sensor selected in the hardware grid.</param>
        public SensorHistoryWindow(HardwareMonitorSessionViewModel session, HardwareTreeNodeViewModel sensor)
            : this()
        {
            _viewModel = new SensorHistoryWindowViewModel(session, sensor);
            _viewModel.PropertyChanged += OnHistoryPropertyChanged;

            DataContext = _viewModel;

            Title = $"{LanguageResources.SensorHistoryHeader} - {_viewModel.SensorName}";

            HistoryPlot.Plot.Axes.DateTimeTicksBottom();
            HistoryPlot.Plot.YLabel(sensor.SensorHistoryUnit);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Defines the dark-theme axis color.
        /// </summary>
        private const string DarkAxisColor = "#D8D8D8";

        /// <summary>
        /// Defines the dark-theme plot area color.
        /// </summary>
        private const string DarkDataBackgroundColor = "#272727";

        /// <summary>
        /// Defines the dark-theme figure background color.
        /// </summary>
        private const string DarkFigureBackgroundColor = "#202020";

        /// <summary>
        /// Defines the dark-theme grid color.
        /// </summary>
        private const string DarkGridColor = "#393939";

        /// <summary>
        /// Defines the light-theme axis color.
        /// </summary>
        private const string LightAxisColor = "#333333";

        /// <summary>
        /// Defines the light-theme plot background color.
        /// </summary>
        private const string LightBackgroundColor = "#FFFFFF";

        /// <summary>
        /// Defines the light-theme grid color.
        /// </summary>
        private const string LightGridColor = "#E4E4E4";

        /// <summary>
        /// Scales the visible time range for each keyboard zoom step.
        /// </summary>
        private const double KeyboardZoomFactor = 0.8;

        /// <summary>
        /// Stores the palette colors used for sensor lines.
        /// </summary>
        private static readonly string[] SensorLineColors =
        [
            "#4C91E9", "#E67E42", "#46B896", "#B58CE8", "#E0B347",
            "#E36C87", "#56B7D4", "#A5B85A", "#DD80C5", "#A59BF0",
        ];

        /// <summary>
        /// Triggers periodic graph refreshes.
        /// </summary>
        private readonly DispatcherTimer _refreshTimer;

        /// <summary>
        /// Supplies the graph with selected live or recorded observations.
        /// </summary>
        private readonly SensorHistoryWindowViewModel _viewModel;

        /// <summary>
        /// Identifies the selection, sample boundaries, and appearance of the rendered graph.
        /// </summary>
        private int? _lastRenderedSignature;

        /// <summary>
        /// Stores the right-side axis for each additional measurement unit.
        /// </summary>
        private readonly Dictionary<string, IYAxis> _additionalAxes = new(StringComparer.Ordinal);

        /// <summary>
        /// Stores the labels and colors displayed in the chart legend.
        /// </summary>
        private IReadOnlyList<SensorHistoryLegendEntry> _legendEntries = Array.Empty<SensorHistoryLegendEntry>();

        /// <summary>
        /// Indicates whether incoming values should keep the complete retained history in view.
        /// </summary>
        private bool _automaticOverviewEnabled = true;

        /// <summary>
        /// Tracks pointer movement for a potential plot drag.
        /// </summary>
        private bool _plotPointerPressed;

        /// <summary>
        /// Stores where a plot drag began.
        /// </summary>
        private Point _plotPointerPressPosition;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the writer for exceptions handled by the history window.
        /// </summary>
        internal HardwareMonitorExceptionLogWriter ExceptionLogWriter { get; init; }

        #endregion

        #region Protected

        /// <summary>
        /// Handles sensor history chart shortcuts and the window dismiss shortcut.
        /// </summary>
        /// <param name="e">The key event.</param>
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            if (!e.Handled && HistoryPlot.IsFocused)
            {
                if (Global.HotKeys.ZoomIn.Matches(e) || Global.HotKeys.ZoomInKeypad.Matches(e))
                {
                    ZoomHorizontal(KeyboardZoomFactor);
                    e.Handled = true;
                }
                else if (Global.HotKeys.ZoomOut.Matches(e) || Global.HotKeys.ZoomOutKeypad.Matches(e))
                {
                    ZoomHorizontal(1 / KeyboardZoomFactor);
                    e.Handled = true;
                }
                else if (Global.HotKeys.AutomaticOverview.Matches(e) || Global.HotKeys.AutomaticOverviewKeypad.Matches(e))
                {
                    EnableAutomaticOverview();
                    e.Handled = true;
                }
            }

            if (!e.Handled && Global.HotKeys.Dismiss.Matches(e))
            {
                Close();
                e.Handled = true;
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Starts history tracking, refreshes the graph, and starts the refresh timer.
        /// </summary>
        /// <param name="sender">The event source.</param>
        /// <param name="e">The event data.</param>
        private void OnOpened(object sender, EventArgs e)
        {
            if (_viewModel == null)
            {
                return;
            }

            _viewModel.Start();
            RefreshGraph();

            // Start the periodic graph refresh timer.
            _refreshTimer.Start();
        }

        /// <summary>
        /// Stops the refresh timer, detaches event handlers, and disposes the history view model.
        /// </summary>
        /// <param name="sender">The event source.</param>
        /// <param name="e">The event data.</param>
        private void OnClosed(object sender, EventArgs e)
        {
            _refreshTimer.Stop();
            _refreshTimer.Tick -= OnRefreshTimerTick;

            HistoryPlot.InteractionFailed -= OnPlotInteractionFailed;

            if (_viewModel != null)
            {
                _viewModel.PropertyChanged -= OnHistoryPropertyChanged;
            }

            _viewModel?.Dispose();
        }

        /// <summary>
        /// Logs the failed plot interaction and schedules the history window to close.
        /// </summary>
        /// <param name="sender">The history plot.</param>
        /// <param name="exception">The pointer processing exception.</param>
        private void OnPlotInteractionFailed(object sender, Exception exception)
        {
            ExceptionLogWriter?.WriteException("Sensor history plot interaction", exception);
            Dispatcher.UIThread.Post(Close);
        }

        /// <summary>
        /// Clears the render signature when series labels or selection change.
        /// Updates the window title when the sensor label changes.
        /// </summary>
        /// <param name="sender">The event source.</param>
        /// <param name="e">The changed property.</param>
        private void OnHistoryPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SensorHistoryWindowViewModel.SensorName))
            {
                Title = $"{LanguageResources.SensorHistoryHeader} - {_viewModel.SensorName}";

                _lastRenderedSignature = null;
            }
            else if (e.PropertyName == nameof(SensorHistoryWindowViewModel.SelectedSensors))
            {
                _lastRenderedSignature = null;
            }
        }

        /// <summary>
        /// Refreshes the graph or closes it when its owning connection is gone.
        /// </summary>
        /// <param name="sender">The event source.</param>
        /// <param name="e">The event data.</param>
        private void OnRefreshTimerTick(object sender, EventArgs e)
        {
            if (_viewModel == null || _viewModel.IsSessionDisposed)
            {
                Close();
                return;
            }

            _viewModel.Refresh();
            RefreshGraph();
        }

        /// <summary>
        /// Disables automatic scaling when a vertical wheel movement is received.
        /// </summary>
        /// <param name="sender">The event source.</param>
        /// <param name="e">The wheel event.</param>
        private void OnPlotPointerWheelChanged(object sender, PointerWheelEventArgs e)
        {
            if (e.Delta.Y != 0)
            {
                StopAutomaticOverview();
            }
        }

        /// <summary>
        /// Remembers the start of a potential pan or zoom drag.
        /// </summary>
        /// <param name="sender">The event source.</param>
        /// <param name="e">The pointer event.</param>
        private void OnPlotPointerPressed(object sender, PointerPressedEventArgs e)
        {
            var properties = e.GetCurrentPoint(HistoryPlot).Properties;

            if (properties.IsLeftButtonPressed || properties.IsRightButtonPressed)
            {
                _plotPointerPressed       = true;
                _plotPointerPressPosition = e.GetPosition(HistoryPlot);
            }
        }

        /// <summary>
        /// Disables automatic scaling when a pressed pointer moves beyond the drag threshold.
        /// </summary>
        /// <param name="sender">The event source.</param>
        /// <param name="e">The pointer event.</param>
        private void OnPlotPointerMoved(object sender, PointerEventArgs e)
        {
            if (!_plotPointerPressed)
            {
                return;
            }

            var properties = e.GetCurrentPoint(HistoryPlot).Properties;

            if (!properties.IsLeftButtonPressed && !properties.IsRightButtonPressed)
            {
                _plotPointerPressed = false;
                return;
            }

            var movement = e.GetPosition(HistoryPlot) - _plotPointerPressPosition;

            if (movement.X * movement.X + movement.Y * movement.Y > 9)
            {
                _plotPointerPressed = false;

                StopAutomaticOverview();
            }
        }

        /// <summary>
        /// Ends drag detection when the pointer is released.
        /// </summary>
        /// <param name="sender">The event source.</param>
        /// <param name="e">The pointer event.</param>
        private void OnPlotPointerReleased(object sender, PointerReleasedEventArgs e)
        {
            _plotPointerPressed = false;
        }

        /// <summary>
        /// Returns to automatically fitting all currently retained values.
        /// </summary>
        /// <param name="sender">The event source.</param>
        /// <param name="e">The click event.</param>
        private void AutoOverviewButtonClick(object sender, RoutedEventArgs e)
        {
            EnableAutomaticOverview();
        }

        /// <summary>
        /// Fits the plotted values into the visible axes.
        /// </summary>
        private void EnableAutomaticOverview()
        {
            _automaticOverviewEnabled    = true;
            AutoOverviewButton.IsEnabled = false;

            lock (HistoryPlot.Plot.Sync)
            {
                HistoryPlot.Plot.Axes.AutoScale();
            }

            HistoryPlot.Refresh();
        }

        /// <summary>
        /// Scales the visible time range around its midpoint.
        /// </summary>
        /// <param name="factor">The multiplier applied to the current time range.</param>
        private void ZoomHorizontal(double factor)
        {
            lock (HistoryPlot.Plot.Sync)
            {
                var limits = HistoryPlot.Plot.Axes.GetLimits();
                var span   = limits.Right - limits.Left;

                if (!double.IsFinite(span) || span <= 0)
                {
                    return;
                }

                var newSpan = Math.Max(span * factor, TimeSpan.FromSeconds(1).TotalDays);
                var center  = limits.Left + span / 2;

                HistoryPlot.Plot.Axes.SetLimitsX(center - newSpan / 2, center + newSpan / 2);
            }

            StopAutomaticOverview();
            HistoryPlot.Refresh();
        }

        /// <summary>
        /// Disables automatic axis scaling and enables the overview button.
        /// </summary>
        private void StopAutomaticOverview()
        {
            _automaticOverviewEnabled    = false;
            AutoOverviewButton.IsEnabled = true;
        }

        /// <summary>
        /// Plots selected sensor histories at their exact timestamps with separate axes for distinct units.
        /// </summary>
        private void RefreshGraph()
        {
            if (_viewModel == null)
            {
                return;
            }

            var fontSize   = Global.FontManager.GlobalFontSize;
            var fontFamily = Global.FontManager.GlobalFontFamily;

            var selected        = _viewModel.SelectedSensors;
            var samplesBySensor = new Dictionary<SensorHistorySeriesViewModel, IReadOnlyList<SensorHistorySample>>();
            var signature       = new HashCode();

            signature.Add(_viewModel.IsRecordedHistorySelected);
            signature.Add(ActualThemeVariant);
            signature.Add(fontSize);
            signature.Add(fontFamily);

            // Add each selected sensor's identity, unit, and sample boundaries to the render signature.
            foreach (var series in selected)
            {
                var samples = _viewModel.GetSamples(series);
                samplesBySensor.Add(series, samples);

                signature.Add(series.Sensor.SensorHardwareID);
                signature.Add(series.Sensor.SensorID);
                signature.Add(series.Sensor.SensorHistoryUnit);
                signature.Add(series.DisplayName);
                signature.Add(samples.Count);

                if (samples.Count > 0)
                {
                    signature.Add(samples[0].TimestampUtc);
                    signature.Add(samples[^1].TimestampUtc);
                    signature.Add(samples[^1].Value);
                }
            }

            var currentSignature = signature.ToHashCode();

            if (_lastRenderedSignature == currentSignature)
            {
                return;
            }

            _lastRenderedSignature = currentSignature;

            var legend = new List<SensorHistoryLegendEntry>(selected.Count);

            lock (HistoryPlot.Plot.Sync)
            {
                UpdatePlotSeries(selected, samplesBySensor, legend);
                ApplyTheme();
                ApplyFont(fontFamily, fontSize);

                if (_automaticOverviewEnabled && legend.Count > 0)
                {
                    HistoryPlot.Plot.Axes.AutoScale();
                }
            }

            if (!_legendEntries.SequenceEqual(legend))
            {
                _legendEntries                = legend;
                SeriesLegendItems.ItemsSource = _legendEntries;
                SeriesLegend.IsVisible        = _legendEntries.Count > 1;
            }

            HistoryPlot.Refresh();
        }

        /// <summary>
        /// Replaces the plotted series and assigns a Y axis to each measurement unit.
        /// </summary>
        /// <param name="selected">The ordered list of selected series.</param>
        /// <param name="samplesBySensor">The samples for each selected series.</param>
        /// <param name="legend">Receives the names and colors of the plotted series.</param>
        private void UpdatePlotSeries(IReadOnlyList<SensorHistorySeriesViewModel> selected,
            Dictionary<SensorHistorySeriesViewModel, IReadOnlyList<SensorHistorySample>> samplesBySensor,
            List<SensorHistoryLegendEntry> legend)
        {
            var plot        = HistoryPlot.Plot;
            var primaryAxis = plot.Axes.Left;
            var primaryUnit = selected.Count == 0 ? string.Empty : selected[0].Sensor.SensorHistoryUnit;

            var activeRightUnits = new HashSet<string>(StringComparer.Ordinal);

            plot.Clear();

            if (!string.Equals(primaryAxis.Label.Text, primaryUnit, StringComparison.Ordinal))
            {
                primaryAxis.Label.Text = primaryUnit;
                primaryAxis.Range.Reset();
            }

            // Assign each selected series a Y axis by unit and a palette color by index.
            for (int seriesIndex = 0; seriesIndex < selected.Count; ++seriesIndex)
            {
                var series  = selected[seriesIndex];
                var samples = samplesBySensor[series];

                if (samples.Count == 0)
                {
                    continue;
                }

                var axis = primaryAxis;
                var unit = series.Sensor.SensorHistoryUnit;

                if (!string.Equals(unit, primaryUnit, StringComparison.Ordinal))
                {
                    if (!_additionalAxes.TryGetValue(unit, out axis))
                    {
                        axis = plot.Axes.AddRightAxis();

                        axis.Label.Text = unit;
                        _additionalAxes.Add(unit, axis);
                    }

                    activeRightUnits.Add(unit);
                }

                var times  = new DateTime[samples.Count];
                var values = new double  [samples.Count];

                // Copy sample timestamps and convert raw values using this sensor's display unit.
                for (int sampleIndex = 0; sampleIndex < samples.Count; ++sampleIndex)
                {
                    times [sampleIndex] = samples[sampleIndex].TimestampUtc.ToLocalTime();
                    values[sampleIndex] = double.IsNaN(samples[sampleIndex].Value)
                        ? double.NaN
                        : _viewModel.ConvertValue(series, samples[sampleIndex].Value);
                }

                var colorText = SensorLineColors[seriesIndex % SensorLineColors.Length];

                var line = plot.Add.Scatter(times, values);
                line.MarkerSize = 0;
                line.LineWidth  = 2;
                line.Color      = new Color(colorText);
                line.LegendText = series.DisplayName;
                line.Axes.YAxis = axis;

                legend.Add(new SensorHistoryLegendEntry(series.DisplayName, colorText));
            }

            // Remove each right-side axis that no longer serves a series.
            foreach (var entry in _additionalAxes.ToArray())
            {
                if (!activeRightUnits.Contains(entry.Key))
                {
                    plot.Axes.Remove(entry.Value);
                    _additionalAxes.Remove(entry.Key);
                }
            }
        }

        /// <summary>
        /// Sets plot backgrounds, grid lines, and axis colors for the current theme.
        /// </summary>
        private void ApplyTheme()
        {
            if (ActualThemeVariant == ThemeVariant.Dark)
            {
                HistoryPlot.Plot.FigureBackground.Color = new Color(DarkFigureBackgroundColor);
                HistoryPlot.Plot.DataBackground.Color   = new Color(DarkDataBackgroundColor);
                HistoryPlot.Plot.Grid.MajorLineColor    = new Color(DarkGridColor);
                HistoryPlot.Plot.Axes.Color(new Color(DarkAxisColor));
            }
            else
            {
                HistoryPlot.Plot.FigureBackground.Color = new Color(LightBackgroundColor);
                HistoryPlot.Plot.DataBackground.Color   = new Color(LightBackgroundColor);
                HistoryPlot.Plot.Grid.MajorLineColor    = new Color(LightGridColor);
                HistoryPlot.Plot.Axes.Color(new Color(LightAxisColor));
            }
        }

        /// <summary>
        /// Sets the font family and size of axis labels and tick labels.
        /// </summary>
        /// <param name="fontFamily">The configured font family.</param>
        /// <param name="fontSize">The configured font size.</param>
        private void ApplyFont(string fontFamily, double fontSize)
        {
            // Apply the configured font to each axis label and its tick labels.
            foreach (var axis in HistoryPlot.Plot.Axes.GetAxes())
            {
                axis.TickLabelStyle.FontName = fontFamily;
                axis.TickLabelStyle.FontSize = (float)fontSize;

                axis.Label.FontName = fontFamily;
                axis.Label.FontSize = (float)fontSize;
            }
        }

        #endregion
    }
}
