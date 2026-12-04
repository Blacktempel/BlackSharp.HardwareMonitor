// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.UI.Views;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Opens the application update confirmation as a modal Avalonia window.
    /// </summary>
    internal sealed class AvaloniaApplicationUpdateDialogService : IApplicationUpdateDialogService
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="AvaloniaApplicationUpdateDialogService"/> class.
        /// </summary>
        /// <param name="owner">The owner of the modal update window.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="owner"/> is <see langword="null"/>.</exception>
        public AvaloniaApplicationUpdateDialogService(Window owner)
        {
            _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        }

        #endregion

        #region Fields

        /// <summary>
        /// The window disabled during update confirmation.
        /// </summary>
        private readonly Window _owner;

        #endregion

        #region Public

        /// <inheritdoc/>
        public Task<bool> ConfirmAsync(ApplicationUpdateResult update)
        {
            var window = new ApplicationUpdateWindow
            {
                DataContext = update,
            };

            return window.ShowDialog<bool>(_owner);
        }

        #endregion
    }
}
