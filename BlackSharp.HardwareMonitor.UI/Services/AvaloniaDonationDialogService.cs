// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.UI.Views;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Presents the donation dialog with an Avalonia owner window.
    /// </summary>
    public sealed class AvaloniaDonationDialogService : IDonationDialogService
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="AvaloniaDonationDialogService"/> class.
        /// </summary>
        /// <param name="owner">The window that owns the donation dialog.</param>
        public AvaloniaDonationDialogService(Window owner)
        {
            _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the owner window associated with this instance.
        /// </summary>
        private readonly Window _owner;

        #endregion

        #region Public

        /// <inheritdoc/>
        public async Task ShowDonationAsync()
        {
            var dialog = new DonationReminderWindow();

            if (_owner.Screens.ScreenFromWindow(_owner) is { Scaling: > 0 } screen && screen.WorkingArea.Width > 0)
            {
                dialog.MaxWidth = screen.WorkingArea.Width / screen.Scaling;
            }

            await dialog.ShowDialog(_owner);
        }

        #endregion
    }
}
