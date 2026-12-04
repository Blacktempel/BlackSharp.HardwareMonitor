// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Path = Avalonia.Controls.Shapes.Path;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies navigation and expansion using the scaled MOSAIC templates.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class NavigationLayoutTests
    {
        #region Public

        /// <summary>
        /// Verifies that the expander lays out a directional arrow and shows its content when opened.
        /// </summary>
        /// <param name="direction">The direction in which the expander opens.</param>
        [DataRow(ExpandDirection.Up)]
        [DataRow(ExpandDirection.Down)]
        [DataRow(ExpandDirection.Left)]
        [DataRow(ExpandDirection.Right)]
        [TestMethod]
        public async Task ExpanderUsesTheArrowForItsDirection(ExpandDirection direction)
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var text     = new TextBlock { Text = "Optional details" };
                var expander = new Expander { Header = "Details", Content = text, ExpandDirection = direction };
                var window   = new Window { Width = 520, Height = 320, Content = expander };

                try
                {
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var header = expander.GetVisualDescendants().OfType<ToggleButton>().Single(button => button.Name == "ExpanderHeader");
                    var arrow  = header.GetVisualDescendants().OfType<Path>().Single(path => path.Name == "ExpandCollapseChevron");

                    Assert.IsNotNull(arrow.Data);
                    Assert.IsFalse(header.IsChecked);

                    // Act
                    expander.IsExpanded = true;
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(text.IsEffectivelyVisible);
                    Assert.IsTrue(header.IsChecked);
                    Assert.AreEqual(direction is ExpandDirection.Left or ExpandDirection.Right, arrow.Height > arrow.Width);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that the pager lays pips out on the selected axis and synchronizes page selection.
        /// </summary>
        [TestMethod]
        public async Task PagerReorientsItsPipsAndKeepsTheSelectedPage()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var pager  = new PipsPager { NumberOfPages = 4, SelectedPageIndex = 1 };
                var window = new Window { Width = 520, Height = 320, Content = pager };

                try
                {
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var pips = pager.GetVisualDescendants().OfType<ListBox>().Single(item => item.Name == "PART_PipsPagerList");
                    var pip  = pips.ContainerFromIndex(1) as ListBoxItem;
                    var last = pips.ContainerFromIndex(2) as ListBoxItem;

                    Assert.IsNotNull(pip);
                    Assert.IsNotNull(last);
                    Assert.IsTrue(pip.IsSelected);
                    Assert.IsGreaterThan(pip.Bounds.X, last.Bounds.X);

                    // Act
                    pager.Orientation = Orientation.Vertical;
                    pager.SelectedPageIndex = 2;
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    var selected = pips.ContainerFromIndex(2) as ListBoxItem;
                    var previous = pips.ContainerFromIndex(1) as ListBoxItem;

                    Assert.IsNotNull(selected);
                    Assert.IsNotNull(previous);
                    Assert.IsTrue(selected.IsSelected);
                    Assert.AreEqual(2, pips.SelectedIndex);
                    Assert.IsGreaterThan(previous.Bounds.Y, selected.Bounds.Y);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that the navigation template shows expanded destination text and the default back icon at a consistent size.
        /// </summary>
        [TestMethod]
        public async Task NavigatingToAChildShowsItsHeaderAndBackIcon()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(async () =>
            {
                // Arrange
                var root   = new ContentPage { Header = "Overview", Content = new TextBlock { Text = "All items" } };
                var child  = new ContentPage { Header = "Details", Content = new TextBlock { Text = "One selected item" } };
                var pages  = new NavigationPage { Content = root, PageTransition = null };
                var window = new Window { Width = 680, Height = 440, Content = pages };

                try
                {
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var barHeight = pages.BarHeight;
                    Assert.IsFalse(pages.CanGoBack);

                    // Act
                    await pages.PushAsync(child, null);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    var presenters = pages.GetVisualDescendants().OfType<ContentPresenter>();
                    var title      = presenters.Single(presenter => presenter.Name == "PART_Header");
                    var back       = pages.GetVisualDescendants().OfType<Path>().Single(path => path.Name == "PART_BackButtonDefaultIcon");

                    Assert.IsTrue(pages.CanGoBack);
                    Assert.AreSame(child, pages.CurrentPage);
                    Assert.IsTrue(title.IsEffectivelyVisible);
                    Assert.AreEqual("Details", title.Content);
                    Assert.IsTrue(back.IsEffectivelyVisible);
                    Assert.IsGreaterThan(0D, back.Width);
                    Assert.AreEqual(back.Width, back.Height);
                    Assert.AreEqual(barHeight, pages.BarHeight);

                    // Act
                    await pages.PopAsync(null);

                    // Assert
                    Assert.AreSame(root, pages.CurrentPage);
                    Assert.IsFalse(pages.CanGoBack);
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
