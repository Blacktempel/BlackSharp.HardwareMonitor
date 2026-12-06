// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.MVVM.ComponentModel;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Provides presentation state and commands for remote update target.
    /// </summary>
    public sealed class RemoteUpdateTargetViewModel : ViewModelBase, ILocalizedViewModel
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="RemoteUpdateTargetViewModel"/> class.
        /// </summary>
        /// <param name="target">The service that can be updated.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="target"/> is <see langword="null"/>.
        /// </exception>
        public RemoteUpdateTargetViewModel(RemoteUpdateTarget target)
        {
            Target = target ?? throw new ArgumentNullException(nameof(target));

            LocalizedViewModelSubscriptions.Register(this);
        }

        #endregion

        #region Fields

        private bool   _isEligible;
        private bool   _isSelected;
        private double _progressPercent;
        private string _statusText = string.Empty;

        /// <summary>
        /// Stores the last update status shown for the target.
        /// </summary>
        private RemoteUpdateStatus _updateStatus;

        /// <summary>
        /// Stores the local message shown in place of a remote status.
        /// </summary>
        private LocalizedMessage _statusMessage;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the display name.
        /// </summary>
        public string DisplayName => Target.DisplayName;

        /// <summary>
        /// Gets the connection summary.
        /// </summary>
        public string ConnectionSummary => $"{Target.ConnectionOptions.Host}:{Target.ConnectionOptions.Port}";

        /// <summary>
        /// Gets the target.
        /// </summary>
        public RemoteUpdateTarget Target { get; }

        /// <summary>
        /// Gets or sets a value indicating whether the selected condition is present.
        /// </summary>
        public bool IsSelected
        {
            get => _isSelected;
            set => SetField(ref _isSelected, value);
        }

        /// <summary>
        /// Gets or sets a value indicating whether the eligible condition is present.
        /// </summary>
        public bool IsEligible
        {
            get => _isEligible;
            private set => SetField(ref _isEligible, value);
        }

        /// <summary>
        /// Gets or sets the progress percent.
        /// </summary>
        public double ProgressPercent
        {
            get => _progressPercent;
            private set => SetField(ref _progressPercent, value);
        }

        /// <summary>
        /// Gets or sets the status text.
        /// </summary>
        public string StatusText
        {
            get => _statusText;
            private set => SetField(ref _statusText, value);
        }

        #endregion

        #region Public

        /// <summary>
        /// Applies status.
        /// </summary>
        /// <param name="status">The status used by the operation.</param>
        /// <param name="selectWhenEligible">The select when eligible used by the operation.</param>
        public void ApplyStatus(RemoteUpdateStatus status, bool selectWhenEligible = true)
        {
            if (status == null)
            {
                return;
            }

            _updateStatus   = status;
            _statusMessage  = null;

            ProgressPercent = status.ProgressPercent.GetValueOrDefault();
            RefreshLocalization();

            if (status.State == RemoteUpdateJobState.UpdateAvailable)
            {
                IsEligible = true;
                IsSelected = selectWhenEligible;
            }
        }

        /// <summary>
        /// Updates failure.
        /// </summary>
        /// <param name="exception">The exception that describes the reported failure.</param>
        public void SetFailure(Exception exception)
        {
            if (exception is null)
            {
                SetLocalizedStatus(nameof(LanguageResources.RemoteUpdateFailed));
            }
            else
            {
                SetStatus(exception.Message);
            }

            IsEligible = false;
            IsSelected = false;
        }

        /// <summary>
        /// Updates status.
        /// </summary>
        /// <param name="status">The status used by the operation.</param>
        public void SetStatus(string status)
        {
            _updateStatus  = null;
            _statusMessage = null;
            StatusText     = status ?? string.Empty;
        }

        #endregion

        #region Internal

        /// <summary>
        /// Sets a locally translated status for the update target.
        /// </summary>
        /// <param name="resourceKey">The message resource key.</param>
        internal void SetLocalizedStatus(string resourceKey)
        {
            _updateStatus  = null;
            _statusMessage = new LocalizedMessage(resourceKey);
            RefreshLocalization();
        }

        #endregion

        #region Private

        /// <inheritdoc/>
        void ILocalizedViewModel.RefreshLocalization() => RefreshLocalization();

        /// <summary>
        /// Updates the display text for the last known status.
        /// </summary>
        private void RefreshLocalization()
        {
            if (_updateStatus is not null)
            {
                StatusText = HardwareMonitorTranslation.RemoteUpdateStatus(_updateStatus);
            }
            else if (_statusMessage is not null)
            {
                StatusText = _statusMessage.Text;
            }
        }

        #endregion
    }
}
