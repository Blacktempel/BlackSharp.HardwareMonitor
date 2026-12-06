// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Collections;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.MVVM.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.ComponentModel;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Provides presentation state and commands for remote update window.
    /// </summary>
    public sealed class RemoteUpdateWindowViewModel : ViewModelBase
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="RemoteUpdateWindowViewModel"/> class.
        /// </summary>
        /// <param name="targets">The targets used by the operation.</param>
        /// <param name="clientFactory">The client factory used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <param name="autoSelectEligible">The auto select eligible used by the operation.</param>
        /// <param name="userCancellationTimeoutSeconds">
        /// The user cancellation timeout seconds used by the operation.
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="clientFactory"/> is <see langword="null"/>.
        /// </exception>
        public RemoteUpdateWindowViewModel(
            IReadOnlyList<RemoteUpdateTarget> targets,
            IRemoteUpdateClientFactory clientFactory,
            CancellationToken cancellationToken,
            bool autoSelectEligible = true,
            int userCancellationTimeoutSeconds = 30)
        {
            _clientFactory      = clientFactory ?? throw new ArgumentNullException(nameof(clientFactory));
            _cancellationToken  = cancellationToken;
            _autoSelectEligible = autoSelectEligible;

            _userCancellationTimeoutSeconds = Math.Clamp(userCancellationTimeoutSeconds, 5, 300);

            Targets = new ObservableCollectionEx<RemoteUpdateTargetViewModel>(
                (targets ?? Array.Empty<RemoteUpdateTarget>())
                    .Select(target => new RemoteUpdateTargetViewModel(target)));

            // Observe selection changes on each target in this update window.
            foreach (var target in Targets)
            {
                target.PropertyChanged += OnTargetPropertyChanged;
            }

            StartCommand  = new AsyncRelayCommand(StartAsync, CanStart);
            CancelCommand = new RelayCommand(RequestClose, () => !IsRunning);
            CloseCommand  = new RelayCommand(RequestClose, () => IsCompleted);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the cancellation token state associated with this instance.
        /// </summary>
        private readonly CancellationToken           _cancellationToken;

        /// <summary>
        /// Stores the client factory state associated with this instance.
        /// </summary>
        private readonly IRemoteUpdateClientFactory  _clientFactory;

        /// <summary>
        /// Stores the auto select eligible state associated with this instance.
        /// </summary>
        private readonly bool                        _autoSelectEligible;

        /// <summary>
        /// Defines the maximum duration allowed for user cancellation timeout seconds.
        /// </summary>
        private readonly int                         _userCancellationTimeoutSeconds;
        private bool                                 _isCompleted;
        private bool                                 _isRunning;
        private bool                                 _updatingSelection;

        #endregion

        #region Properties

        /// <summary>
        /// Gets a value indicating whether cel command can be performed.
        /// </summary>
        public IRelayCommand CancelCommand { get; }

        /// <summary>
        /// Gets the close command.
        /// </summary>
        public IRelayCommand CloseCommand { get; }

        /// <summary>
        /// Gets the start command.
        /// </summary>
        public IAsyncRelayCommand StartCommand { get; }

        /// <summary>
        /// Gets the targets associated with this instance.
        /// </summary>
        public ObservableCollectionEx<RemoteUpdateTargetViewModel> Targets { get; }

        /// <summary>
        /// Gets or sets the all selected.
        /// </summary>
        public bool AllSelected
        {
            get => Targets.Count > 0 && Targets.TrueForAll(target => target.IsSelected);
            set
            {
                // Suppress per-target aggregate notifications until the complete select-all operation is applied.
                _updatingSelection = true;

                try
                {
                    foreach (var target in Targets)
                    {
                        target.IsSelected = value && target.IsEligible;
                    }
                }
                finally
                {
                    _updatingSelection = false;
                }

                OnPropertyChanged();
                StartCommand.NotifyCanExecuteChanged();
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the completed condition is present.
        /// </summary>
        public bool IsCompleted
        {
            get => _isCompleted;
            private set
            {
                if (SetField(ref _isCompleted, value))
                {
                    CloseCommand.NotifyCanExecuteChanged();
                }
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the running condition is present.
        /// </summary>
        public bool IsRunning
        {
            get => _isRunning;
            private set
            {
                if (SetField(ref _isRunning, value))
                {
                    StartCommand.NotifyCanExecuteChanged();
                    CancelCommand.NotifyCanExecuteChanged();
                }
            }
        }

        #endregion

        #region Public

        /// <summary>
        /// Initializes async.
        /// </summary>
        /// <returns>The value produced by initialize async.</returns>
        public async Task InitializeAsync()
        {
            if (IsRunning || IsCompleted)
            {
                return;
            }

            IsRunning = true;

            try
            {
                // Check targets concurrently because each one is an independent network endpoint.
                await Task.WhenAll(Targets.Select(CheckTargetAsync)).ConfigureAwait(true);
            }
            finally
            {
                IsRunning = false;
                OnPropertyChanged(nameof(AllSelected));
                StartCommand.NotifyCanExecuteChanged();
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Determines whether start.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private bool CanStart()
        {
            return !IsRunning
                && !IsCompleted
                && Targets.Contains(target => target.IsEligible && target.IsSelected);
        }

        /// <summary>
        /// Processes check target async for the remote update window component.
        /// </summary>
        /// <param name="target">The logical processor targeted by the operation.</param>
        /// <returns>The value produced by check target async.</returns>
        private async Task CheckTargetAsync(RemoteUpdateTargetViewModel target)
        {
            try
            {
                // Create a short-lived client per target so failures and authentication state cannot leak across systems.
                var client = _clientFactory.Create(target.Target.ConnectionOptions);
                var status = await client
                    .CheckAsync(false, _cancellationToken)
                    .ConfigureAwait(true);

                target.ApplyStatus(status, _autoSelectEligible);
            }
            catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                target.SetFailure(ex);
            }
        }

        /// <summary>
        /// Raises the close request for this window.
        /// </summary>
        private void RequestClose()
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Processes run target async for the remote update window component.
        /// </summary>
        /// <param name="target">The logical processor targeted by the operation.</param>
        /// <param name="clientRequestID">The client request identifier.</param>
        /// <returns>The value produced by run target async.</returns>
        private async Task RunTargetAsync(RemoteUpdateTargetViewModel target, string clientRequestID)
        {
            try
            {
                // Start the remote operation once, then poll its durable request ID so reconnects
                // cannot accidentally launch a duplicate update.
                var client = _clientFactory.Create(target.Target.ConnectionOptions);
                var status = await client
                    .StartAsync(
                        clientRequestID,
                        false,
                        _cancellationToken,
                        _userCancellationTimeoutSeconds)
                    .ConfigureAwait(true);

                target.ApplyStatus(status);
                var reconnectDeadlineUtc = DateTime.UtcNow.AddMinutes(10);

                // Poll the remote update job until it reaches a terminal state or cancellation is requested.
                while (status.State.IsActive())
                {
                    // Wait one second between status requests. The exception filter below
                    // checks the reconnect deadline when a status request fails.
                    await Task.Delay(TimeSpan.FromSeconds(1), _cancellationToken).ConfigureAwait(true);

                    try
                    {
                        status = await client.GetStatusAsync(_cancellationToken).ConfigureAwait(true);

                        target.ApplyStatus(status);
                    }
                    catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch when (DateTime.UtcNow < reconnectDeadlineUtc)
                    {
                        target.SetLocalizedStatus(nameof(LanguageResources.RemoteUpdateWaitingForService));

                        await Task.Delay(TimeSpan.FromSeconds(2), _cancellationToken).ConfigureAwait(true);
                    }
                }
            }
            catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                target.SetFailure(ex);
            }
        }

        /// <summary>
        /// Starts async.
        /// </summary>
        /// <returns>The value produced by start async.</returns>
        private async Task StartAsync()
        {
            if (!CanStart())
            {
                return;
            }

            IsRunning = true;

            try
            {
                var requestID = Guid.NewGuid().ToString("D");
                var tasks = Targets
                    .Where(target => target.IsEligible && target.IsSelected)
                    .Select(target => RunTargetAsync(target, requestID))
                    .ToArray();

                await Task.WhenAll(tasks).ConfigureAwait(true);

                IsCompleted = true;
            }
            finally
            {
                IsRunning = false;
            }
        }

        /// <summary>
        /// Updates the aggregate selection when a target's selection changes.
        /// </summary>
        /// <param name="sender">The target that raised the notification.</param>
        /// <param name="args">Identifies the changed property.</param>
        private void OnTargetPropertyChanged(object sender, PropertyChangedEventArgs args)
        {
            if (!_updatingSelection && args.PropertyName == nameof(RemoteUpdateTargetViewModel.IsSelected))
            {
                OnPropertyChanged(nameof(AllSelected));
                StartCommand.NotifyCanExecuteChanged();
            }
        }

        #endregion

        #region Events

        /// <summary>
        /// Occurs when a command requests that the window close.
        /// </summary>
        public event EventHandler CloseRequested;

        #endregion
    }
}
