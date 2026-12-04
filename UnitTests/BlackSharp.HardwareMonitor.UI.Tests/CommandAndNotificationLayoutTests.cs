// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies that themed command surfaces keep labels and notifications usable.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class CommandAndNotificationLayoutTests
    {
        #region Public

        /// <summary>
        /// Verifies that plain notifications and detailed warnings use separate readable card templates.
        /// </summary>
        [TestMethod]
        public async Task NotificationCardsKeepBothPlainAndMultilineTextReadable()
        {
            // Arrange
            await using var renderer = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await renderer.Dispatch(() =>
            {
                // Arrange
                const string plainText = "Connection restored";
                const string title     = "Observation unavailable";
                const string message   = "The current reading is not available. The previous reading remains in the chart.";

                var notification = new Notification(title, message, NotificationType.Warning, TimeSpan.Zero);
                var manager      = new WindowNotificationManager { MaxItems = 2 };
                var window       = new Window { Width = 680, Height = 420, Content = manager };

                try
                {
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    // Act
                    manager.Show(plainText);
                    manager.Show(notification);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    var cards  = manager.GetVisualDescendants().OfType<NotificationCard>().ToArray();
                    Assert.HasCount(2, cards);

                    var simple = cards.Single(card => Equals(card.Content, plainText));
                    var detail = cards.Single(card => ReferenceEquals(card.Content, notification));
                    var label  = simple.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == plainText);
                    var header = detail.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == title);
                    var body   = detail.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Text == message);

                    Assert.IsTrue(label.IsEffectivelyVisible && header.IsEffectivelyVisible && body.IsEffectivelyVisible);
                    Assert.IsTrue(detail.Classes.Contains(":warning"));
                    Assert.AreEqual(simple.Width, detail.Width);
                    Assert.AreEqual(TextWrapping.Wrap, body.TextWrapping);
                    Assert.IsGreaterThan(0D, body.MaxHeight);
                    Assert.IsTrue(double.IsFinite(body.MaxHeight));
                }
                finally
                {
                    manager.CloseAll();
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that an icon-only compact bar retains a readable overflow menu for labeled actions.
        /// </summary>
        [TestMethod]
        public async Task CommandBarKeepsLabeledCommandsUsableWhenPrimaryItemsAreCompact()
        {
            // Arrange
            await using var renderer = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await renderer.Dispatch(() =>
            {
                // Arrange
                var open     = new CommandBarButton { Label = "Open" };
                var pin      = new CommandBarToggleButton { Label = "Pin" };
                var details  = new CommandBarButton { Label = "Details" };
                var favorite = new CommandBarToggleButton { Label = "Favorite" };
                var bar      = new CommandBar
                {
                    DefaultLabelPosition     = CommandBarDefaultLabelPosition.Bottom,
                    IsDynamicOverflowEnabled = false,
                    PrimaryCommands          = { open, new CommandBarSeparator(), pin },
                    SecondaryCommands        = { details, new CommandBarSeparator(), favorite },
                };

                var window = new Window { Width = 560, Height = 330, Content = bar };

                try
                {
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var barWidth       = open.Width;
                    var overflowButton = bar.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PART_OverflowButton");
                    Assert.IsTrue(overflowButton.IsEffectivelyVisible);
                    Assert.IsGreaterThan(0D, barWidth);

                    // Act
                    bar.DefaultLabelPosition = CommandBarDefaultLabelPosition.Collapsed;
                    bar.IsOpen = true;
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    var popup = bar.GetVisualDescendants().OfType<Popup>().Single(item => item.Name == "PART_OverflowPopup");
                    Assert.IsTrue(popup.IsOpen);
                    Assert.IsLessThan(barWidth, open.Width);
                    Assert.AreEqual(open.Width, pin.Width);
                    Assert.IsTrue(details.IsInOverflow && favorite.IsInOverflow);
                    Assert.IsTrue(details.GetVisualDescendants().OfType<TextBlock>().Any(text => text.IsEffectivelyVisible && text.Text == "Details"));
                    Assert.IsTrue(favorite.GetVisualDescendants().OfType<TextBlock>().Any(text => text.IsEffectivelyVisible && text.Text == "Favorite"));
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
