// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BlackSharp.UI.Avalonia.Data;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies the layout metrics consumed by the styled input templates.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class ScaledInputLayoutTests
    {
        #region Public

        /// <summary>
        /// Verifies that larger tick bands resize both slider orientations. Slider values stay unchanged.
        /// </summary>
        [TestMethod]
        public async Task SlidersApplyNewTickTrackSizesInBothOrientations()
        {
            // Arrange
            await using var renderer = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await renderer.Dispatch(() =>
            {
                // Arrange
                var horizontal = new Slider { Value = 40, TickPlacement = TickPlacement.Outside, TickFrequency = 10 };
                var vertical   = new Slider { Value = 60, TickPlacement = TickPlacement.Outside, TickFrequency = 10, Height = 200, Orientation = Orientation.Vertical };
                var window     = new Window
                {
                    Width   = 550,
                    Height  = 360,
                    Content = new StackPanel { Children = { horizontal, vertical } },
                };

                try
                {
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var horizontalTrack = horizontal.GetVisualDescendants().OfType<Grid>().Single(grid => grid.Name == "HorizontalTemplate");
                    var verticalTrack   = vertical.GetVisualDescendants().OfType<Grid>().Single(grid => grid.Name == "VerticalTemplate");

                    var baselineHeight = horizontalTrack.RowDefinitions[0].Height.Value;
                    var baselineWidth  = verticalTrack.ColumnDefinitions[0].Width.Value;
                    Assert.IsGreaterThan(0D, baselineHeight);
                    Assert.IsGreaterThan(0D, baselineWidth);

                    // Act
                    ScaledControlLayout.SetFirstRowHeight(horizontalTrack, baselineHeight * 1.75);
                    ScaledControlLayout.SetLastRowHeight(horizontalTrack, baselineHeight * 1.75);
                    ScaledControlLayout.SetFirstColumnWidth(verticalTrack, baselineWidth * 1.75);
                    ScaledControlLayout.SetLastColumnWidth(verticalTrack, baselineWidth * 1.75);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.AreEqual(baselineHeight * 1.75, horizontalTrack.RowDefinitions[0].Height.Value);
                    Assert.AreEqual(horizontalTrack.RowDefinitions[0].Height, horizontalTrack.RowDefinitions[^1].Height);
                    Assert.AreEqual(baselineWidth * 1.75, verticalTrack.ColumnDefinitions[0].Width.Value);
                    Assert.AreEqual(verticalTrack.ColumnDefinitions[0].Width, verticalTrack.ColumnDefinitions[^1].Width);
                    Assert.AreEqual(40D, horizontal.Value);
                    Assert.AreEqual(60D, vertical.Value);

                    // Act
                    ScaledControlLayout.SetFirstRowHeight(horizontalTrack, double.PositiveInfinity);
                    ScaledControlLayout.SetLastColumnWidth(verticalTrack, -1);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.AreEqual(horizontalTrack.RowDefinitions[0].Height, horizontalTrack.RowDefinitions[^1].Height);
                    Assert.AreEqual(verticalTrack.ColumnDefinitions[0].Width, verticalTrack.ColumnDefinitions[^1].Width);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that the Fluent refresh spinner uses a valid local size and relinquishes its override when cleared.
        /// </summary>
        [TestMethod]
        public async Task RefreshIndicatorResizesAndClearsItsLocalResource()
        {
            // Arrange
            await using var renderer = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await renderer.Dispatch(() =>
            {
                // Arrange
                const string indicatorResource = "RefreshVisualizerIndicatorSize";
                const double requestedSize     = 46;

                var visualizer = new RefreshVisualizer();
                var window     = new Window { Width = 400, Height = 220, Content = visualizer };

                try
                {
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    Assert.IsTrue(visualizer.Resources.TryGetResource(indicatorResource, null, out var original));
                    Assert.IsInstanceOfType<double>(original);
                    Assert.IsGreaterThan(0D, (double)original);

                    // Act
                    ScaledFluentResources.SetRefreshIndicatorSize(visualizer, requestedSize);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(visualizer.Resources.TryGetResource(indicatorResource, null, out var scaled));
                    Assert.AreEqual(requestedSize, scaled);
                    Assert.IsTrue(visualizer.GetVisualDescendants().OfType<Control>()
                        .Any(indicator => indicator.Width == requestedSize && indicator.Height == requestedSize));

                    // Act
                    ScaledFluentResources.SetRefreshIndicatorSize(visualizer, double.NaN);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsFalse(visualizer.Resources.TryGetResource(indicatorResource, null, out _));
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        #endregion
    }
}
