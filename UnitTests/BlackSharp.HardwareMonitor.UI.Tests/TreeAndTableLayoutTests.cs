// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BlackSharp.UI.Avalonia.Data;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies template metrics on expanded tree nodes and populated table columns.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class TreeAndTableLayoutTests
    {
        #region Public

        /// <summary>
        /// Verifies expanded children indent consistently and collapsing the parent hides both levels.
        /// </summary>
        [TestMethod]
        public async Task TreeIndentFollowsTheTemplateAcrossExpandedNodes()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var root  = new TreeViewItem { Header = "System", IsExpanded = true };
                var group = new TreeViewItem { Header = "Temperatures", IsExpanded = true };
                var leaf  = new TreeViewItem { Header = "First reading" };
                group.Items.Add(leaf);
                root.Items.Add(group);

                var tree   = new TreeView { Items = { root } };
                var window = new Window { Width = 550, Height = 400, Content = tree };

                try
                {
                    // Act
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    var rootHeader = FindTreeHeader(root);
                    var indent = ScaledFluentResources.GetTreeIndent(rootHeader);
                    Assert.IsGreaterThan(0D, indent);
                    Assert.AreEqual(indent, ScaledFluentResources.GetTreeIndent(FindTreeHeader(group)));
                    Assert.AreEqual(indent, ScaledFluentResources.GetTreeIndent(FindTreeHeader(leaf)));

                    var rootText  = FindTreeLabel(root);
                    var groupText = FindTreeLabel(group);
                    var leafText  = FindTreeLabel(leaf);
                    var groupX    = groupText.TranslatePoint(default, tree)!.Value.X;
                    var leafX     = leafText.TranslatePoint(default, tree)!.Value.X;
                    Assert.IsTrue(leafText.IsEffectivelyVisible);
                    Assert.IsGreaterThan(rootText.TranslatePoint(default, tree)!.Value.X, groupX);
                    Assert.IsGreaterThan(groupX, leafX);

                    // Act
                    root.IsExpanded = false;
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(rootText.IsEffectivelyVisible);
                    Assert.IsFalse(groupText.IsEffectivelyVisible);
                    Assert.IsFalse(leafText.IsEffectivelyVisible);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that the table uses the configured column width. Headers and populated rows use equal padding.
        /// </summary>
        [TestMethod]
        public async Task TableKeepsDataCellsAlignedWithTheirHeaders()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var column = new TableViewColumn
                {
                    Header       = "Sensor",
                    Width        = new GridLength(140),
                    CellTemplate = new FuncDataTemplate<string>((value, _) => new TextBlock { Text = value }),
                };
                var table = new TableView { ItemsSource = new[] { "Probe A", "Probe B" }, CanUserResizeColumns = true };
                table.Columns.Add(column);
                var window = new Window { Width = 480, Height = 320, Content = table };

                try
                {
                    // Act
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    var header = table.GetVisualDescendants().OfType<TableViewColumnHeader>().Single(control => Equals(control.Content, "Sensor"));
                    var cells  = table.GetVisualDescendants().OfType<TableViewCell>().Where(cell => ReferenceEquals(cell.Column, column)).ToArray();
                    Assert.HasCount(2, cells);
                    Assert.IsGreaterThan(0D, header.Padding.Left);
                    Assert.IsTrue(cells.All(cell => cell.Padding.Left == header.Padding.Left));
                    Assert.IsTrue(cells.All(cell => Math.Abs(cell.Bounds.Width - header.Bounds.Width) < 0.01));
                    Assert.AreEqual(140D, column.ActualWidth, 0.01);

                    var texts = cells.SelectMany(cell => cell.GetVisualDescendants().OfType<TextBlock>()).Select(label => label.Text).ToArray();
                    CollectionAssert.AreEquivalent(new[] { "Probe A", "Probe B" }, texts);

                    var resizer = header.GetVisualDescendants().OfType<Thumb>().Single(control => control.Name == "PART_Resizer");
                    Assert.IsTrue(resizer.IsEffectivelyVisible);
                    Assert.IsGreaterThan(0D, resizer.Width);

                    // Act
                    column.Width = new GridLength(190);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.AreEqual(190D, column.ActualWidth, 0.01);
                    Assert.IsTrue(cells.All(cell => Math.Abs(cell.Bounds.Width - header.Bounds.Width) < 0.01));
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        #endregion

        #region Private

        /// <summary>
        /// Finds the templated header that belongs to the given tree item.
        /// </summary>
        /// <param name="item">The tree item owning the header.</param>
        /// <returns>The realized Fluent header grid.</returns>
        private static Grid FindTreeHeader(TreeViewItem item)
        {
            return item.GetVisualDescendants().OfType<Grid>()
                .First(grid => grid.Name == "PART_Header" && ReferenceEquals(grid.TemplatedParent, item));
        }

        /// <summary>
        /// Finds the visible label of the item header.
        /// </summary>
        /// <param name="item">The tree item owning the label.</param>
        /// <returns>The text block displaying the item header.</returns>
        private static TextBlock FindTreeLabel(TreeViewItem item)
        {
            return FindTreeHeader(item).GetVisualDescendants().OfType<TextBlock>().Single(text => Equals(text.Text, item.Header));
        }

        #endregion
    }
}
