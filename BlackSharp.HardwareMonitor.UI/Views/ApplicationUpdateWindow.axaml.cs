// SPDX-License-Identifier: MPL-2.0

using Avalonia.Interactivity;
using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.HardwareMonitor.UI.Controls;
using BlackSharp.UI.Avalonia.Markdown.Events;
using System.Diagnostics;

namespace BlackSharp.HardwareMonitor.UI.Views
{
    /// <summary>
    /// Displays the available version and renders its GitHub release notes.
    /// </summary>
    public sealed partial class ApplicationUpdateWindow : HardwareMonitorWindow
    {
        #region Constructor

        /// <summary>
        /// Initializes the update window and resolves relative Markdown links against the update repository.
        /// </summary>
        public ApplicationUpdateWindow()
        {
            InitializeComponent();

            ReleaseNotesViewer.BaseUri = new Uri(
                $"https://github.com/{HardwareMonitorUpdateDefaults.RepositoryOwner}/{HardwareMonitorUpdateDefaults.RepositoryName}/");
        }

        #endregion

        #region Private

        /// <summary>
        /// Closes the window.
        /// </summary>
        /// <param name="sender">The button that raised the event.</param>
        /// <param name="e">The click event arguments.</param>
        private void CancelClick(object sender, RoutedEventArgs e)
        {
            Close(false);
        }

        /// <summary>
        /// Closes the window and confirms the update.
        /// </summary>
        /// <param name="sender">The button that raised the event.</param>
        /// <param name="e">The click event arguments.</param>
        private void ContinueClick(object sender, RoutedEventArgs e)
        {
            Close(true);
        }

        /// <summary>
        /// Opens the clicked release-notes link with the system launcher.
        /// </summary>
        /// <param name="sender">The Markdown viewer that raised the event.</param>
        /// <param name="e">The event arguments containing the link URI.</param>
        private async void ReleaseNotesLinkClicked(object sender, MarkdownLinkClickedEventArgs e)
        {
            try
            {
                if (!await Launcher.LaunchUriAsync(e.Uri))
                {
                    Trace.TraceWarning("The system launcher could not open a release-notes link.");
                }
            }
            catch (Exception exception)
            {
                Trace.TraceWarning("The system launcher could not open a release-notes link: {0}", exception.Message);
            }
        }

        #endregion
    }
}
