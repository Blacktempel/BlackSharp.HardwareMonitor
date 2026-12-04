// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Views;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Provides the avalonia remote update dialog service implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class AvaloniaRemoteUpdateDialogService : IRemoteUpdateDialogService
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="AvaloniaRemoteUpdateDialogService"/> class.
        /// </summary>
        /// <param name="owner">The owner used by the operation.</param>
        /// <param name="clientFactory">The client factory used by the operation.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="owner"/> is <see langword="null"/>.
        /// </exception>
        public AvaloniaRemoteUpdateDialogService(Window owner, IRemoteUpdateClientFactory clientFactory)
        {
            _owner         = owner ?? throw new ArgumentNullException(nameof(owner));
            _clientFactory = clientFactory ?? throw new ArgumentNullException(nameof(clientFactory));
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the client factory state associated with this instance.
        /// </summary>
        private readonly IRemoteUpdateClientFactory _clientFactory;

        /// <summary>
        /// Stores the owner state associated with this instance.
        /// </summary>
        private readonly Window                     _owner;

        #endregion

        #region Public

        /// <inheritdoc/>
        public async Task ShowAsync(IReadOnlyList<RemoteUpdateTarget> targets, CancellationToken cancellationToken)
        {
            var window = new RemoteUpdateWindow();
            var viewModel = new RemoteUpdateWindowViewModel(targets, _clientFactory, cancellationToken);

            viewModel.CloseRequested += (_, _) => window.Close();

            window.DataContext = viewModel;

            var dialogTask = window.ShowDialog(_owner);

            await viewModel.InitializeAsync().ConfigureAwait(true);

            await dialogTask.ConfigureAwait(true);
        }

        #endregion
    }
}
