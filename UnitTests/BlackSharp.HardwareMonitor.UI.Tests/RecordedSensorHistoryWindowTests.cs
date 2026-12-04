// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Data;
using BlackSharp.HardwareMonitor.UI.Services;
using BlackSharp.HardwareMonitor.UI.Views;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.DataAccess.Sqlite;
using CommunityToolkit.Mvvm.Input;
using ScottPlot.Avalonia;
using ScottPlot.Plottables;
using System.Diagnostics;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies the chart and controls of a history window using imported observations.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class RecordedSensorHistoryWindowTests
    {
        #region Public

        /// <summary>
        /// Verifies the observations shown for each range and source. Switching sources retains the selected range.
        /// </summary>
        [TestMethod]
        public async Task ChangingTheRecordedRangeRemovesOlderPointsFromThePlot()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory();

            try
            {
                var database = await CreateRecordingAsync(Path.Combine(directory.FullName, "fixture.db"));
                await using var renderer = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

                var latestReading = await renderer.Dispatch<double>(async () =>
                {
                    // Arrange
                    using var monitoredSession = await StartImportedSessionAsync(database);

                    var root   = monitoredSession.Hardware.Single();
                    var sensor = root.Children.SelectMany(group => group.Children).Single(node => node.SensorID == "temperature");
                    var window = new SensorHistoryWindow(monitoredSession, sensor);

                    try
                    {
                        window.Show();
                        Dispatcher.UIThread.RunJobs();

                        var viewModel = (SensorHistoryWindowViewModel)window.DataContext;
                        var range     = window.GetVisualDescendants().OfType<ComboBox>().Single();
                        var chart     = window.FindControl<AvaPlot>("HistoryPlot");
                        Assert.IsNotNull(chart);
                        Assert.IsTrue(range.IsEffectivelyVisible);

                        var fullDay = await ReadPlottedValuesAsync(chart, 2);
                        CollectionAssert.AreEqual(new[] { 24D, 31D }, fullDay);

                        var selector = window.GetVisualDescendants().OfType<ToggleButton>()
                            .Single(button => Equals(button.Content, LanguageResources.SensorHistorySelectSensorsHeader));
                        selector.IsChecked = true;
                        Dispatcher.UIThread.RunJobs();

                        var filter = window.GetVisualDescendants().OfType<TextBox>()
                            .Single(box => box.PlaceholderText == LanguageResources.SensorHistoryFilterSensorsPlaceholder);
                        Assert.IsTrue(filter.IsEffectivelyVisible);

                        // Act
                        range.SelectedItem = viewModel.HistoryRanges.Single(item => item.Value == SensorHistoryRange.OneHour);
                        filter.Text        = "unrepresented observation";
                        Dispatcher.UIThread.RunJobs();

                        var lastHour = await ReadPlottedValuesAsync(chart, 1);

                        // Assert
                        var noMatches = window.GetVisualDescendants().OfType<TextBlock>()
                            .Single(item => item.Text == LanguageResources.HardwareSearchNoResults);
                        Assert.IsTrue(noMatches.IsEffectivelyVisible);
                        Assert.AreEqual(SensorHistoryRange.OneHour, viewModel.SelectedHistoryRange.Value);

                        var overview = window.FindControl<Button>("AutoOverviewButton");
                        Assert.IsNotNull(overview);
                        Assert.IsFalse(overview.IsEnabled);

                        var center = chart.TranslatePoint(new Point(chart.Bounds.Width / 2, chart.Bounds.Height / 2), window);
                        Assert.IsNotNull(center);

                        // Act
                        window.MouseWheel(center.Value, new Vector(0, 1));
                        Dispatcher.UIThread.RunJobs();

                        // Assert
                        Assert.IsTrue(overview.IsEnabled);

                        chart.Focus();
                        chart.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.NumPad0 });
                        Assert.IsFalse(overview.IsEnabled);

                        var recorded = window.GetVisualDescendants().OfType<CheckBox>()
                            .Single(box => Equals(box.Content, LanguageResources.RecordedHistoryHeader));

                        // Act
                        recorded.IsChecked           = false;
                        window.RequestedThemeVariant = ThemeVariant.Dark;
                        await ReadPlottedValuesAsync(chart, 0);

                        // Assert
                        Assert.IsFalse(range.IsEffectivelyVisible);
                        Assert.AreEqual(new ScottPlot.Color("#202020"), chart.Plot.FigureBackground.Color);

                        // Act
                        recorded.IsChecked = true;
                        var restored = await ReadPlottedValuesAsync(chart, 1);

                        // Assert
                        Assert.IsTrue(range.IsEffectivelyVisible);
                        CollectionAssert.AreEqual(lastHour, restored);

                        window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                        Assert.IsFalse(window.IsVisible);

                        return lastHour.Single();
                    }
                    finally
                    {
                        window.Close();
                    }
                }, CancellationToken.None);

                // Assert
                Assert.AreEqual(31D, latestReading);
            }
            finally
            {
                await RecordingFixtureDirectory.DeleteAsync(directory);
            }
        }

        /// <summary>
        /// Verifies history axes, overview gestures and dismissal when the connection is disposed.
        /// Checks that legend entries appear in separate rows below the chart.
        /// </summary>
        [TestMethod]
        public async Task SensorSelectionChangesTheAxesAndDisposingTheSessionClosesTheWindow()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory();

            try
            {
                var database = await CreateRecordingAsync(Path.Combine(directory.FullName, "fixture.db"));
                await using var renderer = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

                await renderer.Dispatch(async () =>
                {
                    // Arrange
                    using var monitoredSession = await StartImportedSessionAsync(database);

                    var root   = monitoredSession.Hardware.Single();
                    var sensor = root.Children.SelectMany(group => group.Children).Single(node => node.SensorID == "temperature");
                    var window = new SensorHistoryWindow(monitoredSession, sensor);
                    var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

                    window.Closed += (_, _) => closed.TrySetResult();

                    try
                    {
                        window.Show();
                        Dispatcher.UIThread.RunJobs();

                        var chart       = window.FindControl<AvaPlot>("HistoryPlot");
                        var overview    = window.FindControl<Button>("AutoOverviewButton");
                        var legend      = window.FindControl<ScrollViewer>("SeriesLegend");
                        var legendItems = window.FindControl<ItemsControl>("SeriesLegendItems");

                        Assert.IsNotNull(chart);
                        Assert.IsNotNull(overview);
                        Assert.IsNotNull(legend);
                        Assert.IsNotNull(legendItems);

                        await ReadPlottedValuesAsync(chart, 2);

                        var selector = window.GetVisualDescendants().OfType<ToggleButton>()
                            .Single(button => Equals(button.Content, LanguageResources.SensorHistorySelectSensorsHeader));

                        selector.IsChecked = true;
                        Dispatcher.UIThread.RunJobs();

                        var fan = window.GetVisualDescendants().OfType<CheckBox>()
                            .Single(checkBox => checkBox.DataContext is SensorHistorySeriesViewModel series && series.Sensor.SensorID == "fan");

                        // Act
                        fan.IsChecked = true;
                        await ReadPlottedValuesAsync(chart, 3);
                        Dispatcher.UIThread.RunJobs();

                        // Assert
                        var lines = chart.Plot.GetPlottables<Scatter>().ToArray();

                        Assert.HasCount(2, lines);
                        Assert.IsFalse(chart.Plot.Legend.IsVisible);
                        Assert.IsTrue(legend.IsVisible);

                        var entries = legendItems.Items.OfType<SensorHistoryLegendEntry>().ToArray();
                        CollectionAssert.AreEqual(lines.Select(line => line.LegendText).ToArray(),
                            entries.Select(entry => entry.DisplayName).ToArray());

                        CollectionAssert.AreEqual(lines.Select(line => line.Color).ToArray(),
                            entries.Select(entry => new ScottPlot.Color(entry.ColorText)).ToArray());

                        var legendTop = legend.TranslatePoint(new Point(), chart);
                        Assert.IsNotNull(legendTop);

                        Assert.IsTrue(legendTop.Value.Y >= chart.Bounds.Height);
                        Assert.IsGreaterThan(0D, legend.Margin.Bottom);

                        Assert.AreEqual(ScrollBarVisibility.Disabled, legend.HorizontalScrollBarVisibility);
                        Assert.AreEqual(ScrollBarVisibility.Auto, legend.VerticalScrollBarVisibility);

                        var legendLabels = legendItems.GetVisualDescendants().OfType<TextBlock>()
                            .Where(label => label.DataContext is SensorHistoryLegendEntry).ToArray();

                        Assert.HasCount(2, legendLabels);

                        var firstPosition  = legendLabels[0].TranslatePoint(new Point(), legend);
                        var secondPosition = legendLabels[1].TranslatePoint(new Point(), legend);

                        Assert.IsNotNull(firstPosition);
                        Assert.IsNotNull(secondPosition);

                        Assert.AreEqual(firstPosition.Value.X, secondPosition.Value.X, 0.1);
                        Assert.IsGreaterThanOrEqualTo(firstPosition.Value.Y + legendLabels[0].Bounds.Height, secondPosition.Value.Y);

                        Assert.AreSame(chart.Plot.Axes.Left, lines[0].Axes.YAxis);
                        Assert.AreNotSame(lines[0].Axes.YAxis, lines[1].Axes.YAxis);

                        Assert.AreEqual("RPM", lines[1].Axes.YAxis.Label.Text);
                        Assert.AreEqual(1280D, lines[1].Data.GetScatterPoints().Single().Y);

                        // Arrange
                        var viewModel     = (SensorHistoryWindowViewModel)window.DataContext;
                        var originalRange = viewModel.SelectedHistoryRange;
                        var fanAxis       = lines[1].Axes.YAxis;

                        // Act
                        viewModel.SelectedHistoryRange = viewModel.HistoryRanges.Single(item => item.Value == SensorHistoryRange.OneHour);
                        await ReadPlottedValuesAsync(chart, 2);

                        // Assert
                        Assert.AreSame(fanAxis, chart.Plot.GetPlottables<Scatter>().Last().Axes.YAxis);

                        viewModel.SelectedHistoryRange = originalRange;
                        await ReadPlottedValuesAsync(chart, 3);

                        var limits = chart.Plot.Axes.GetLimits();
                        chart.Focus();
                        chart.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Add });
                        var zoomed = chart.Plot.Axes.GetLimits();

                        Assert.IsTrue(overview.IsEnabled);
                        Assert.IsLessThan(limits.Right - limits.Left, zoomed.Right - zoomed.Left);

                        overview.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                        Assert.IsFalse(overview.IsEnabled);

                        var center = chart.TranslatePoint(new Point(chart.Bounds.Width / 2, chart.Bounds.Height / 2), window);
                        Assert.IsNotNull(center);

                        using var image = chart.Plot.GetImage((int)chart.Bounds.Width, (int)chart.Bounds.Height);

                        // Act
                        window.MouseDown(center.Value, MouseButton.Left);
                        window.MouseMove(center.Value + new Vector(2, 0), RawInputModifiers.LeftMouseButton);

                        // Assert
                        Assert.IsFalse(overview.IsEnabled);

                        // Arrange
                        // An axis added since the last render is absent from ScottPlot's hit-test layout.
                        lock (chart.Plot.Sync)
                        {
                            var pendingAxis = chart.Plot.Axes.AddRightAxis();

                            try
                            {
                                // Act
                                window.MouseMove(center.Value + new Vector(15, 0), RawInputModifiers.LeftMouseButton);
                                window.MouseUp(center.Value + new Vector(15, 0), MouseButton.Left);
                            }
                            finally
                            {
                                chart.Plot.Axes.Remove(pendingAxis);
                            }
                        }

                        Dispatcher.UIThread.RunJobs();

                        // Assert
                        Assert.IsTrue(overview.IsEnabled);
                        Assert.IsTrue(window.IsVisible);

                        // Act
                        fan.IsChecked = false;
                        await ReadPlottedValuesAsync(chart, 2);

                        // Assert
                        Assert.IsFalse(chart.Plot.Legend.IsVisible);
                        Assert.IsFalse(legend.IsVisible);

                        Assert.AreSame(chart.Plot.Axes.Left, chart.Plot.GetPlottables<Scatter>().Single().Axes.YAxis);

                        var temperature = window.GetVisualDescendants().OfType<CheckBox>()
                            .Single(checkBox => checkBox.DataContext is SensorHistorySeriesViewModel series && series.Sensor.SensorID == "temperature");

                        // Act
                        temperature.IsChecked = false;
                        await ReadPlottedValuesAsync(chart, 0);

                        // Assert
                        Assert.IsEmpty(chart.Plot.Axes.Left.Label.Text);

                        monitoredSession.Dispose();
                        await closed.Task.WaitAsync(TimeSpan.FromSeconds(8));

                        Assert.IsFalse(window.IsVisible);
                    }
                    finally
                    {
                        window.Close();
                    }
                }, CancellationToken.None);
            }
            finally
            {
                await RecordingFixtureDirectory.DeleteAsync(directory);
            }
        }

        /// <summary>
        /// Verifies that a chart input exception is logged and closes the history window.
        /// </summary>
        [TestMethod]
        public async Task FailedChartInputClosesTheHistoryWindow()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory();

            try
            {
                await using var renderer = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

                await renderer.Dispatch(() =>
                {
                    // Arrange
                    var owner = new Window();

                    var history = new SensorHistoryWindow
                    {
                        ExceptionLogWriter = new HardwareMonitorExceptionLogWriter(directory.FullName),
                    };

                    try
                    {
                        owner.Show();
                        history.Show(owner);
                        Dispatcher.UIThread.RunJobs();

                        var chart = history.FindControl<AvaPlot>("HistoryPlot");
                        Assert.IsNotNull(chart);

                        using var image = chart.Plot.GetImage((int)chart.Bounds.Width, (int)chart.Bounds.Height);
                        var point = chart.TranslatePoint(new Point(chart.Bounds.Width / 2, chart.Bounds.Height / 2), history);
                        Assert.IsNotNull(point);

                        chart.UserInputProcessor.UserActionResponses.Clear();
                        chart.UserInputProcessor.UserActionResponses.Add(new FailingPointerResponse());

                        // Act
                        history.MouseMove(point.Value);
                        Dispatcher.UIThread.RunJobs();

                        // Assert
                        Assert.IsFalse(history.IsVisible);
                        Assert.IsTrue(owner.IsVisible);

                        var log = File.ReadAllText(directory.GetFiles("*_Log.txt").Single().FullName);
                        StringAssert.Contains(log, "Test chart input failure.");
                    }
                    finally
                    {
                        history.Close();
                        owner.Close();
                    }
                }, CancellationToken.None);
            }
            finally
            {
                await RecordingFixtureDirectory.DeleteAsync(directory);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates an isolated recording with samples on both sides of the available range cutoffs.
        /// </summary>
        /// <param name="path">The fixture database path.</param>
        /// <returns>The opened recording.</returns>
        private static async Task<SensorHistoryDatabase> CreateRecordingAsync(string path)
        {
            var ending = new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc);
            var hardware = new HardwareModel
            {
                HardwareID   = "fixture",
                HardwareKind = HardwareKind.CPU,
                Name         = "Device",
                Sensors      =
                [
                    new SensorModel
                    {
                        SensorID   = "temperature",
                        Name       = "Temperature",
                        SensorKind = SensorKind.Temperature,
                        Unit       = HardwareMonitorUnits.Celsius,
                        Value      = 31,
                    },
                    new SensorModel
                    {
                        SensorID   = "fan",
                        Name       = "Fan",
                        SensorKind = SensorKind.Fan,
                        Unit       = "RPM",
                        Value      = 1280,
                    },
                ],
            };

            await SensorHistoryDatabase.ExportAsync(path,
                new SensorHistoryDatabaseMetadata
                {
                    SourceDisplayName = "Sample capture",
                    Snapshot          = new HardwareMonitorSnapshot { Hardware = [hardware], TimestampUtc = ending },
                },
                [
                    new SensorHistorySeries
                    {
                        HardwareID = hardware.HardwareID,
                        SensorID   = "temperature",
                        Samples    =
                        [
                            new SensorHistoryPoint { TimestampUtc = ending.AddDays(-2) , Value = 12 },
                            new SensorHistoryPoint { TimestampUtc = ending.AddHours(-2), Value = 24 },
                            new SensorHistoryPoint { TimestampUtc = ending             , Value = 31 },
                        ],
                    },
                    new SensorHistorySeries
                    {
                        HardwareID = hardware.HardwareID,
                        SensorID   = "fan",
                        Samples    = [new SensorHistoryPoint { TimestampUtc = ending, Value = 1280 }],
                    },
                ], CancellationToken.None);

            return SensorHistoryDatabase.Open(path);
        }

        /// <summary>
        /// Opens an imported session and activates its hardware tree for the history window.
        /// </summary>
        /// <param name="database">The recording loaded by the test client.</param>
        /// <returns>The active imported session.</returns>
        private static async Task<HardwareMonitorSessionViewModel> StartImportedSessionAsync(SensorHistoryDatabase database)
        {
            var client  = new ImportedHardwareMonitorClient(database.Metadata.Snapshot, "Sample OS", database);
            var session = new HardwareMonitorSessionViewModel(
                new HardwareMonitorConnectionProfile(),
                client,
                new HardwareMonitorSettings(),
                HardwareMonitorSessionKind.Imported,
                new RelayCommand<HardwareMonitorSessionViewModel>(_ => { }),
                new AsyncRelayCommand<HardwareMonitorSessionViewModel>(_ => Task.CompletedTask));

            await session.StartAsync();
            session.SetActive(true);

            return session;
        }

        /// <summary>
        /// Waits for the chart's periodic refresh to publish the expected number of observations.
        /// </summary>
        /// <param name="chart">The chart that renders the selected history range.</param>
        /// <param name="expectedCount">The number of displayed observations.</param>
        /// <returns>The plotted values.</returns>
        private static async Task<double[]> ReadPlottedValuesAsync(AvaPlot chart, int expectedCount)
        {
            var elapsed = Stopwatch.StartNew();

            // Observe each published plot snapshot until the selected range is rendered.
            while (elapsed.Elapsed < TimeSpan.FromSeconds(8))
            {
                var samples = chart.Plot.GetPlottables<Scatter>()
                    .SelectMany(line => line.Data.GetScatterPoints())
                    .Select(point => point.Y)
                    .ToArray();

                if (samples.Length == expectedCount)
                {
                    return samples;
                }

                await Task.Delay(25);
            }

            throw new TimeoutException("The history plot did not render " + expectedCount + " observations.");
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Simulates an unexpected error from ScottPlot's pointer responses.
        /// </summary>
        private sealed class FailingPointerResponse : ScottPlot.Interactivity.IUserActionResponse
        {
            #region Public

            /// <inheritdoc/>
            public ScottPlot.Interactivity.ResponseInfo Execute(ScottPlot.IPlotControl plotControl,
                ScottPlot.Interactivity.IUserAction userInput, ScottPlot.Interactivity.KeyboardState keys)
            {
                throw new InvalidOperationException("Test chart input failure.");
            }

            /// <inheritdoc/>
            public void ResetState(ScottPlot.IPlotControl plotControl)
            {
            }

            #endregion
        }

        #endregion
    }
}
