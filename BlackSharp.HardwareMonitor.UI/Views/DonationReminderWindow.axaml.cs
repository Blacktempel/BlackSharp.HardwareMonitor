// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using BlackSharp.HardwareMonitor.UI.Controls;

namespace BlackSharp.HardwareMonitor.UI.Views
{
    /// <summary>
    /// Presents the optional donation reminder and direct donation links.
    /// </summary>
    public sealed partial class DonationReminderWindow : HardwareMonitorWindow
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="DonationReminderWindow"/> class.
        /// </summary>
        public DonationReminderWindow()
            : this(null)
        {
        }

        /// <summary>
        /// Initializes the donation reminder with an optional URI launcher.
        /// </summary>
        /// <param name="launcher">The URI launcher, or <see langword="null"/> to use the window's platform launcher.</param>
        internal DonationReminderWindow(ILauncher launcher)
        {
            _launcher = launcher;

            InitializeComponent();
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the GitHub Sponsors address used by this window.
        /// </summary>
        private static readonly Uri s_gitHubSponsorsUri = new("https://github.com/sponsors/Blacktempel");

        /// <summary>
        /// Stores the PayPal address used by this window.
        /// </summary>
        private static readonly Uri s_payPalUri          = new("https://paypal.me/Blacktempel");

        /// <summary>
        /// Overrides the platform URI launcher when supplied.
        /// </summary>
        private readonly ILauncher _launcher;

        #endregion

        #region Private

        /// <summary>
        /// Opens the GitHub Sponsors page.
        /// </summary>
        /// <param name="sender">The object that raised the event.</param>
        /// <param name="e">The data associated with the event.</param>
        private async void GitHubSponsorsClick(object sender, RoutedEventArgs e)
        {
            await OpenUriAsync(s_gitHubSponsorsUri);
        }

        /// <summary>
        /// Opens the PayPal page.
        /// </summary>
        /// <param name="sender">The object that raised the event.</param>
        /// <param name="e">The data associated with the event.</param>
        private async void PayPalClick(object sender, RoutedEventArgs e)
        {
            await OpenUriAsync(s_payPalUri);
        }

        /// <summary>
        /// Closes the reminder until its next scheduled display time.
        /// </summary>
        /// <param name="sender">The object that raised the event.</param>
        /// <param name="e">The data associated with the event.</param>
        private void RemindLaterClick(object sender, RoutedEventArgs e)
        {
            Close();
        }

        /// <summary>
        /// Opens the specified address with the operating system's default browser.
        /// </summary>
        /// <param name="uri">The address to open.</param>
        /// <returns>A task that represents the asynchronous operation.</returns>
        private async Task OpenUriAsync(Uri uri)
        {
            try
            {
                var launcher = _launcher ?? GetTopLevel(this)?.Launcher;
                var launched = launcher != null && await launcher.LaunchUriAsync(uri);

                LinkErrorText.IsVisible = !launched;
            }
            catch
            {
                LinkErrorText.IsVisible = true;
            }
        }

        #endregion
    }
}
