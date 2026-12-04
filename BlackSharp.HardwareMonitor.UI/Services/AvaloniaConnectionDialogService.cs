// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Views;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Provides the avalonia connection dialog service implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class AvaloniaConnectionDialogService : IConnectionDialogService
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="AvaloniaConnectionDialogService"/> class.
        /// </summary>
        /// <param name="owner">The owner used by the operation.</param>
        /// <param name="localServiceManager">Supplies the current managed local connection options.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="owner"/> is <see langword="null"/>.
        /// </exception>
        public AvaloniaConnectionDialogService(
            Window owner,
            HardwareMonitorLocalServiceManager localServiceManager = null)
        {
            _owner               = owner ?? throw new ArgumentNullException(nameof(owner));
            _localServiceManager = localServiceManager;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the owner state associated with this instance.
        /// </summary>
        private readonly Window                             _owner;

        /// <summary>
        /// Supplies managed local connection credentials when a loopback profile is created.
        /// </summary>
        private readonly HardwareMonitorLocalServiceManager _localServiceManager;

        #endregion

        #region Public

        /// <inheritdoc/>
        public Task<HardwareMonitorConnectionProfile> ShowAsync(
            HardwareMonitorConnectionProfile profile,
            bool isNew,
            HardwareMonitorSessionViewModel session,
            IHardwareMonitorClientFactory clientFactory)
        {
            ArgumentNullException.ThrowIfNull(profile);

            var window = new ConnectionWindow(
                profile,
                isNew,
                session,
                clientFactory,
                _localServiceManager?.ConnectionOptions);

            return window.ShowDialog<HardwareMonitorConnectionProfile>(_owner);
        }

        #endregion
    }
}
