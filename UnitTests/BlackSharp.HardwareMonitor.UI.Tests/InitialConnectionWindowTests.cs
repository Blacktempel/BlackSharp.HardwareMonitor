// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.UI.Views;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies initial monitoring-mode selection in the offscreen setup window.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class InitialConnectionWindowTests
    {
        #region Public

        /// <summary>
        /// Verifies the local default, exclusive remote selection and the result of the chosen confirmation action.
        /// </summary>
        /// <param name="mode">The mode selected in the dialog.</param>
        /// <param name="continueSetup">Whether to confirm the selected mode.</param>
        [TestMethod]
        [DataRow(InitialConnectionMode.Local, true)]
        [DataRow(InitialConnectionMode.Remote, true)]
        [DataRow(InitialConnectionMode.Remote, false)]
        public async Task SetupDialogReturnsAConnectionModeOnlyWhenConfirmed(InitialConnectionMode mode, bool continueSetup)
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var owner = new Window();
                var view  = new InitialConnectionWindow();

                try
                {
                    owner.Show();
                    var decision = view.ShowDialog<InitialConnectionMode?>(owner);
                    Dispatcher.UIThread.RunJobs();

                    var options = view.GetVisualDescendants().OfType<RadioButton>().ToArray();
                    var local   = options.Single(option => Equals(ToolTip.GetTip(option), LanguageResources.InitialLocalConnectionDescription));
                    var remote  = options.Single(option => Equals(ToolTip.GetTip(option), LanguageResources.InitialRemoteConnectionDescription));

                    Assert.AreEqual(true, local.IsChecked);
                    Assert.AreEqual(false, remote.IsChecked);

                    // Act
                    Click(view, mode == InitialConnectionMode.Local ? local : remote);

                    // Assert
                    Assert.AreEqual(mode == InitialConnectionMode.Local, local.IsChecked);
                    Assert.AreEqual(mode == InitialConnectionMode.Remote, remote.IsChecked);
                    Assert.IsFalse(decision.IsCompleted);

                    // Arrange
                    var buttons = view.GetVisualDescendants().OfType<Button>().ToArray();
                    var accept  = buttons.Single(button => Equals(button.Content, LanguageResources.ContinueHeader));
                    var cancel  = buttons.Single(button => Equals(button.Content, LanguageResources.CancelHeader));
                    Assert.IsTrue(accept.IsDefault);
                    Assert.IsGreaterThan(accept.TranslatePoint(default, view)!.Value.X, cancel.TranslatePoint(default, view)!.Value.X);

                    // Act
                    Click(view, continueSetup ? accept : cancel);

                    // Assert
                    Assert.IsTrue(decision.IsCompletedSuccessfully);
                    Assert.AreEqual(continueSetup ? mode : null, decision.Result);
                    Assert.IsFalse(view.IsVisible);
                }
                finally
                {
                    view.Close();
                    owner.Close();
                }
            }, CancellationToken.None);
        }

        #endregion

        #region Private

        /// <summary>
        /// Sends a pointer click to the given control in the setup window.
        /// </summary>
        /// <param name="window">The root receiving simulated pointer input.</param>
        /// <param name="control">The control receiving the click.</param>
        private static void Click(Window window, Control control)
        {
            var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window);
            Assert.IsNotNull(point);
            window.MouseDown(point.Value, MouseButton.Left, RawInputModifiers.None);
            window.MouseUp(point.Value, MouseButton.Left, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
        }

        #endregion
    }
}
