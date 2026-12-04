// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies the switch and split-button templates have usable controls at the application font size.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class ToggleAndSplitButtonLayoutTests
    {
        #region Public

        /// <summary>
        /// Verifies the indicator fits in the switch track and clicking it updates the checked state.
        /// </summary>
        [TestMethod]
        public async Task ToggleSwitchTrackAndKnobsStayProportional()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var control = new ToggleSwitch { Content = "Show details" };
                var window  = new Window { Width = 350, Height = 200, Content = control };

                try
                {
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var track = control.GetVisualDescendants().OfType<Border>().Single(border => border.Name == "OuterBorder");
                    var knobs = control.GetVisualDescendants().OfType<Ellipse>()
                        .Where(ellipse => ellipse.Name is "SwitchKnobOn" or "SwitchKnobOff").ToArray();

                    Assert.AreEqual(false, control.IsChecked);

                    // Act
                    Click(window, track);

                    // Assert
                    Assert.AreEqual(true, control.IsChecked);
                    Assert.HasCount(2, knobs);
                    Assert.AreEqual(track.Height * 2, track.Width, 0.01);
                    Assert.IsTrue(knobs.All(knob => knob.Width == knob.Height && knob.Width < track.Height));
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Checks that both parts of a split button have usable hit areas.
        /// Only the secondary part opens the flyout.
        /// </summary>
        [TestMethod]
        public async Task SplitButtonKeepsBothActionsReachable()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                int invocations = 0;
                var flyout  = new Flyout { Content = new TextBlock { Text = "Other actions" } };
                var control = new SplitButton { Content = "Apply", Flyout = flyout };
                var window  = new Window { Width = 380, Height = 220, Content = control };
                control.Click += (_, _) => invocations++;

                try
                {
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var buttons   = control.GetVisualDescendants().OfType<Button>().ToArray();
                    var primary   = buttons.Single(button => button.Name == "PART_PrimaryButton");
                    var secondary = buttons.Single(button => button.Name == "PART_SecondaryButton");
                    var chevron   = secondary.GetVisualDescendants().OfType<PathIcon>().Single();

                    Assert.IsGreaterThan(0D, primary.MinWidth);
                    Assert.AreEqual(primary.MinWidth, secondary.MinWidth);
                    Assert.IsGreaterThan(0D, chevron.Width);
                    Assert.AreEqual(chevron.Width, chevron.Height);

                    // Act
                    Click(window, primary);

                    // Assert
                    Assert.AreEqual(1, invocations);
                    Assert.IsFalse(flyout.IsOpen);

                    // Act
                    Click(window, secondary);

                    // Assert
                    Assert.IsTrue(flyout.IsOpen);
                    Assert.AreEqual(1, invocations);
                }
                finally
                {
                    flyout.Hide();
                    window.Close();
                }
            }, CancellationToken.None);
        }

        #endregion

        #region Private

        /// <summary>
        /// Sends a simulated click to the given part of the control template.
        /// </summary>
        /// <param name="window">The window receiving the simulated input.</param>
        /// <param name="part">The part receiving the click.</param>
        private static void Click(Window window, Control part)
        {
            var point = part.TranslatePoint(new Point(part.Bounds.Width / 2, part.Bounds.Height / 2), window);
            Assert.IsNotNull(point);
            window.MouseDown(point.Value, MouseButton.Left, RawInputModifiers.None);
            window.MouseUp(point.Value, MouseButton.Left, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
        }

        #endregion
    }
}
