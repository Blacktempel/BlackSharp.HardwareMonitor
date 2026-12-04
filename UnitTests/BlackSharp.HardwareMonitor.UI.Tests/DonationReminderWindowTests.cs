// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BlackSharp.HardwareMonitor.UI.Tests.Services;
using BlackSharp.HardwareMonitor.UI.Views;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies donation reminder actions on the offscreen platform.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class DonationReminderWindowTests
    {
        #region Public

        /// <summary>
        /// Reports a blocked donation URL, clears the error on a successful launch, then closes the reminder.
        /// </summary>
        /// <param name="throwOnLaunch">Whether the rejected launch returns a faulted task.</param>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task DonationActionsReportFailuresAndAllowDismissal(bool throwOnLaunch)
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                var launcher = new SimulatedUriLauncher
                {
                    AcceptsUri    = false,
                    LaunchFailure = throwOnLaunch ? new InvalidOperationException("Synthetic launch failure") : null
                };
                var window = new DonationReminderWindow(launcher);

                try
                {
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var buttons = window.GetVisualDescendants().OfType<Button>().ToArray();
                    var sponsor = buttons.Single(button => Equals(button.Content, LanguageResources.DonationGitHubSponsorsHeader));
                    var payPal  = buttons.Single(button => Equals(button.Content, LanguageResources.DonationPayPalHeader));
                    var later   = buttons.Single(button => Equals(button.Content, LanguageResources.DonationRemindLaterHeader));
                    var error   = window.FindControl<TextBlock>("LinkErrorText");

                    Assert.IsNotNull(error);
                    Assert.IsFalse(error.IsVisible);

                    // Act
                    sponsor.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Dispatcher.UIThread.RunJobs();
                    var rejectedShowsError = error.IsVisible;

                    launcher.AcceptsUri    = true;
                    launcher.LaunchFailure = null;

                    payPal.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Dispatcher.UIThread.RunJobs();
                    var acceptedClearsError = !error.IsVisible;

                    later.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    CollectionAssert.AreEqual(
                        new[] { new Uri("https://github.com/sponsors/Blacktempel"), new Uri("https://paypal.me/Blacktempel") },
                        launcher.Requests);
                    Assert.IsTrue(rejectedShowsError);
                    Assert.IsTrue(acceptedClearsError);
                    Assert.IsFalse(window.IsVisible);
                }
                finally
                {
                    if (window.IsVisible)
                    {
                        window.Close();
                    }
                }
            }, CancellationToken.None);
        }

        #endregion
    }
}
