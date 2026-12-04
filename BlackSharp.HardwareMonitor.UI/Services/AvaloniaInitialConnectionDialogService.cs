// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.UI.Views;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Presents the initial connection choice in an Avalonia window.
    /// </summary>
    public sealed class AvaloniaInitialConnectionDialogService : IInitialConnectionDialogService
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="AvaloniaInitialConnectionDialogService"/> class.
        /// </summary>
        /// <param name="owner">The window that owns the dialog.</param>
        public AvaloniaInitialConnectionDialogService(Window owner)
        {
            _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        }

        #endregion

        #region Fields

        private readonly Window _owner;

        #endregion

        #region Public

        /// <inheritdoc/>
        public Task<InitialConnectionMode?> ShowAsync()
        {
            return new InitialConnectionWindow().ShowDialog<InitialConnectionMode?>(_owner);
        }

        #endregion
    }
}
