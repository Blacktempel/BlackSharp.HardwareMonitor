// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Views;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Shows the on-screen display settings in a modal Avalonia window.
    /// </summary>
    internal sealed class AvaloniaOnScreenDisplaySettingsDialogService : IOnScreenDisplaySettingsDialogService
    {
        #region Constructor

        /// <summary>
        /// Initializes the service with the dialog's owner.
        /// </summary>
        /// <param name="owner">The window that owns the settings dialog.</param>
        /// <exception cref="ArgumentNullException"><paramref name="owner"/> is <see langword="null"/>.</exception>
        public AvaloniaOnScreenDisplaySettingsDialogService(Window owner)
        {
            _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        }

        #endregion

        #region Fields

        /// <summary>
        /// The owner window passed to the modal dialog.
        /// </summary>
        private readonly Window _owner;

        /// <summary>
        /// Indicates whether the dialog service has been disposed.
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// Holds the settings dialog tracked by this service.
        /// </summary>
        private OnScreenDisplaySettingsWindow _dialog;

        #endregion

        #region Public

        /// <inheritdoc/>
        /// <exception cref="ArgumentNullException"><paramref name="viewModel"/> is <see langword="null"/>.</exception>
        /// <exception cref="ObjectDisposedException">The dialog service has been disposed.</exception>
        public void Show(OnScreenDisplayViewModel viewModel)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentNullException.ThrowIfNull(viewModel);

            if (_dialog != null)
            {
                _dialog.Activate();

                return;
            }

            var dialog = new OnScreenDisplaySettingsWindow(viewModel);
            _dialog = dialog;

            dialog.Closed += OnDialogClosed;

            try
            {
                _ = dialog.ShowDialog(_owner);
            }
            catch
            {
                // Detach the close handler and clear the tracked dialog.
                ReleaseDialog(dialog);

                throw;
            }
        }

        /// <summary>
        /// Marks the service as disposed and closes its tracked dialog.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            if (_dialog is { } dialog)
            {
                ReleaseDialog(dialog);

                dialog.Close();
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Passes the dialog that raised the close event to <see cref="ReleaseDialog"/>.
        /// </summary>
        /// <param name="sender">The settings dialog.</param>
        /// <param name="e">The close event.</param>
        private void OnDialogClosed(object sender, EventArgs e)
        {
            if (sender is OnScreenDisplaySettingsWindow dialog)
            {
                ReleaseDialog(dialog);
            }
        }

        /// <summary>
        /// Detaches the dialog's close handler and clears the stored reference if it points to that dialog.
        /// </summary>
        /// <param name="dialog">The dialog whose subscription is removed.</param>
        private void ReleaseDialog(OnScreenDisplaySettingsWindow dialog)
        {
            dialog.Closed -= OnDialogClosed;

            if (ReferenceEquals(_dialog, dialog))
            {
                _dialog = null;
            }
        }

        #endregion
    }
}
