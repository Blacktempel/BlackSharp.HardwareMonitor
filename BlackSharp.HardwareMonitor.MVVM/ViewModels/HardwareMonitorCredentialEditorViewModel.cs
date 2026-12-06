// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Collections;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.MVVM.ComponentModel;
using BlackSharp.MVVM.Models;
using CommunityToolkit.Mvvm.Input;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Edits a TCP credential's metadata and authentication token.
    /// </summary>
    public sealed class HardwareMonitorCredentialEditorViewModel : ViewModelBase, ILocalizedViewModel
    {
        #region Constructor

        /// <summary>
        /// Copies credential metadata and initializes the token generation and removal commands.
        /// </summary>
        /// <param name="credential">The credential metadata, or null to use default metadata.</param>
        public HardwareMonitorCredentialEditorViewModel(
            HardwareMonitorCredentialInfo credential)
        {
            credential ??= new HardwareMonitorCredentialInfo
            {
                ID   = Guid.NewGuid().ToString("N"),
                Name = LanguageResources.AddCredentialHeader,
                Role = HardwareMonitorAccessRole.User,
            };

            _id          = credential.ID ?? string.Empty;
            _name        = credential.Name ?? string.Empty;
            _enabled     = credential.Enabled;
            SelectedRole = Roles.Find(item => item.Value == credential.Role)
                ?? Roles.First(item => item.Value == HardwareMonitorAccessRole.User);
            IsNew        = string.IsNullOrWhiteSpace(credential.ID);

            if (IsNew)
            {
                // Generate an identifier and token for the new credential.
                _id                  = Guid.NewGuid().ToString("N");
                _authenticationToken = HardwareMonitorAuthenticationToken.Create();
            }

            GenerateTokenCommand = new RelayCommand(() => AuthenticationToken = HardwareMonitorAuthenticationToken.Create());
            RemoveCommand        = new RelayCommand(() => RemoveRequested?.Invoke(this, EventArgs.Empty));

            LocalizedViewModelSubscriptions.Register(this);
        }

        #endregion

        #region Fields

        private string                                       _authenticationToken = string.Empty;
        private bool                                         _enabled;
        private string                                       _id                  = string.Empty;
        private bool                                         _isNew;
        private string                                       _name                = string.Empty;
        private SelectionItem<HardwareMonitorAccessRole>     _selectedRole;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the generate token command.
        /// </summary>
        public IRelayCommand GenerateTokenCommand { get; }

        /// <summary>
        /// Gets the remove command.
        /// </summary>
        public IRelayCommand RemoveCommand { get; }

        /// <summary>
        /// Gets the roles available to TCP credentials.
        /// </summary>
        public ObservableCollectionEx<SelectionItem<HardwareMonitorAccessRole>> Roles { get; } = new(CreateRoles());

        /// <summary>
        /// Gets the can edit identifier.
        /// </summary>
        public bool CanEditID => IsNew;

        /// <summary>
        /// Gets or sets a value indicating whether the new condition is present.
        /// </summary>
        public bool IsNew
        {
            get => _isNew;
            private set
            {
                if (SetField(ref _isNew, value))
                {
                    OnPropertyChanged(nameof(CanEditID));
                }
            }
        }

        /// <summary>
        /// Gets or sets the stable identifier associated with this instance.
        /// </summary>
        public string ID
        {
            get => _id;
            set => SetField(ref _id, value ?? string.Empty);
        }

        /// <summary>
        /// Gets or sets the name.
        /// </summary>
        public string Name
        {
            get => _name;
            set => SetField(ref _name, value ?? string.Empty);
        }

        /// <summary>
        /// Gets or sets the selected hardware monitor access role.
        /// </summary>
        public SelectionItem<HardwareMonitorAccessRole> SelectedRole
        {
            get => _selectedRole;
            set => SetField(
                ref _selectedRole,
                value ?? Roles.First(item => item.Value == HardwareMonitorAccessRole.User));
        }

        /// <summary>
        /// Gets or sets the enabled.
        /// </summary>
        public bool Enabled
        {
            get => _enabled;
            set => SetField(ref _enabled, value);
        }

        /// <summary>
        /// Gets or sets the authentication token.
        /// </summary>
        public string AuthenticationToken
        {
            get => _authenticationToken;
            set => SetField(ref _authenticationToken, value ?? string.Empty);
        }

        #endregion

        #region Public

        /// <summary>
        /// Creates an editor with a generated identifier and token.
        /// </summary>
        /// <returns>The editor for a new TCP credential.</returns>
        public static HardwareMonitorCredentialEditorViewModel CreateNew()
        {
            var result = new HardwareMonitorCredentialEditorViewModel(
                new HardwareMonitorCredentialInfo
                {
                    Name = LanguageResources.AddCredentialHeader,
                });

            result.IsNew = true;

            return result;
        }

        /// <summary>
        /// Creates update.
        /// </summary>
        /// <returns>A new update instance.</returns>
        public HardwareMonitorCredentialUpdate CreateUpdate()
        {
            return new HardwareMonitorCredentialUpdate
            {
                ID                  = ID.Trim(),
                Name                = Name.Trim(),
                Role                = SelectedRole?.Value ?? HardwareMonitorAccessRole.User,
                Enabled             = Enabled,
                AuthenticationToken = AuthenticationToken.Trim(),
            };
        }

        /// <summary>
        /// Creates fingerprint.
        /// </summary>
        /// <returns>A new fingerprint instance.</returns>
        public string CreateFingerprint()
        {
            return string.Join(
                "|",
                ID.Trim(),
                Name.Trim(),
                SelectedRole?.Value ?? HardwareMonitorAccessRole.User,
                Enabled,
                AuthenticationToken.Trim());
        }

        /// <summary>
        /// Processes mark persisted for the hardware monitor credential editor component.
        /// </summary>
        public void MarkPersisted()
        {
            IsNew = false;
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates the access roles with the current labels.
        /// </summary>
        /// <returns>The translated roles.</returns>
        private static SelectionItem<HardwareMonitorAccessRole>[] CreateRoles() =>
        [
            new(HardwareMonitorAccessRole.Administrator, LanguageResources.AdministratorRoleHeader),
            new(HardwareMonitorAccessRole.User         , LanguageResources.UserRoleHeader         ),
        ];

        /// <summary>
        /// Updates the role labels and retains the selected role.
        /// </summary>
        void ILocalizedViewModel.RefreshLocalization()
        {
            SelectedRole = LocalizedChoices.Refresh(Roles, SelectedRole, CreateRoles());
        }

        #endregion

        #region Events

        /// <summary>
        /// Requests removal of this credential from the editor.
        /// </summary>
        internal event EventHandler RemoveRequested;

        #endregion
    }
}
