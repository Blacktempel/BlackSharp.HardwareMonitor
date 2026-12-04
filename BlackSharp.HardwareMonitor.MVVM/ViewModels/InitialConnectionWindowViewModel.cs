// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.MVVM.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Provides the presentation state for the initial connection choice.
    /// </summary>
    public sealed class InitialConnectionWindowViewModel : ViewModelBase
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="InitialConnectionWindowViewModel"/> class.
        /// </summary>
        public InitialConnectionWindowViewModel()
        {
            CancelCommand   = new RelayCommand(() => CloseRequested?.Invoke(this, null));
            ContinueCommand = new RelayCommand(() => CloseRequested?.Invoke(this, SelectedMode));
        }

        #endregion

        #region Fields

        private InitialConnectionMode _selectedMode = InitialConnectionMode.Local;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the command that dismisses the initial connection dialog.
        /// </summary>
        public IRelayCommand CancelCommand { get; }

        /// <summary>
        /// Gets the command that accepts the selected connection mode.
        /// </summary>
        public IRelayCommand ContinueCommand { get; }

        /// <summary>
        /// Gets or sets a value indicating whether the local connection mode is selected.
        /// </summary>
        public bool IsLocalSelected
        {
            get => SelectedMode == InitialConnectionMode.Local;
            set
            {
                if (value)
                {
                    SelectedMode = InitialConnectionMode.Local;
                }
            }
        }

        /// <summary>
        /// Gets or sets a value indicating whether the remote connection mode is selected.
        /// </summary>
        public bool IsRemoteSelected
        {
            get => SelectedMode == InitialConnectionMode.Remote;
            set
            {
                if (value)
                {
                    SelectedMode = InitialConnectionMode.Remote;
                }
            }
        }

        /// <summary>
        /// Gets or sets the selected initial connection mode.
        /// </summary>
        public InitialConnectionMode SelectedMode
        {
            get => _selectedMode;
            set
            {
                if (SetField(ref _selectedMode, value))
                {
                    OnPropertyChanged(nameof(IsLocalSelected ));
                    OnPropertyChanged(nameof(IsRemoteSelected));
                }
            }
        }

        #endregion

        #region Events

        /// <summary>
        /// Supplies the selected connection mode, or <see langword="null"/> when canceled.
        /// </summary>
        public event EventHandler<InitialConnectionMode?> CloseRequested;

        #endregion
    }
}
