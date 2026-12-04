// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Views;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Presents and manages the Avalonia settings window.
    /// </summary>
    public sealed class AvaloniaSettingsDialogService : ISettingsDialogService
    {
        #region Constructor

        /// <summary>
        /// Initializes a new Avalonia settings dialog service.
        /// </summary>
        /// <param name="owner">The window that owns the settings dialog.</param>
        /// <param name="configurationDirectory">The data directory used by the current application process.</param>
        public AvaloniaSettingsDialogService(Window owner, string configurationDirectory)
        {
            _owner                  = owner ?? throw new ArgumentNullException(nameof(owner));
            _configurationDirectory = Path.GetFullPath(configurationDirectory);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the owner state associated with this instance.
        /// </summary>
        private readonly Window _owner;

        /// <summary>
        /// Stores the data directory used by the current application process.
        /// </summary>
        private readonly string _configurationDirectory;

        /// <summary>
        /// Stores the disposed state associated with this instance.
        /// </summary>
        private bool           _disposed;

        /// <summary>
        /// Stores the known settings window entries used by this component.
        /// </summary>
        private SettingsWindow _settingsWindow;

        #endregion

        #region Public

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            if (_settingsWindow is { } window)
            {
                ReleaseWindow(window);
                window.Close();
            }
        }

        /// <inheritdoc/>
        public void Show(MainWindowViewModel mainWindowViewModel)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            ArgumentNullException.ThrowIfNull(mainWindowViewModel);

            if (_settingsWindow != null)
            {
                _settingsWindow.Activate();

                return;
            }

            var window      = new SettingsWindow(mainWindowViewModel, _configurationDirectory);
            _settingsWindow = window;

            window.Closed += OnSettingsWindowClosed;

            try
            {
                _ = window.ShowDialog(_owner);
            }
            catch
            {
                ReleaseWindow(window);

                throw;
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Releases the settings window that raised the close event.
        /// </summary>
        /// <param name="sender">The settings window that closed.</param>
        /// <param name="e">The close event arguments.</param>
        private void OnSettingsWindowClosed(object sender, EventArgs e)
        {
            if (sender is SettingsWindow window)
            {
                ReleaseWindow(window);
            }
        }

        /// <summary>
        /// Detaches the settings window's close handler and clears the tracked reference.
        /// </summary>
        /// <param name="window">The settings window to release.</param>
        private void ReleaseWindow(SettingsWindow window)
        {
            window.Closed -= OnSettingsWindowClosed;

            if (ReferenceEquals(_settingsWindow, window))
            {
                _settingsWindow = null;
            }
        }

        #endregion
    }
}
