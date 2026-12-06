// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using BlackSharp.HardwareMonitor.Contracts.Updates;
using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.MVVM.Dialogs;
using BlackSharp.MVVM.Dialogs.Enums;
using BlackSharp.UI.Avalonia.Windows.Dialogs;
using BlackSharp.UI.Avalonia.Windows.Dialogs.Enums;
using System.Reflection;
using System.Text;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Notifies users about unknown SMBus identities and offers a minimal prefilled GitHub issue.
    /// </summary>
    public sealed class AvaloniaUnknownSMBusDialogService
    {
        #region Constructor

        /// <summary>
        /// Initializes a dialog service owned by the main window.
        /// </summary>
        /// <param name="owner">The main application window.</param>
        public AvaloniaUnknownSMBusDialogService(Window owner)
            : this(owner, null)
        {
        }

        /// <summary>
        /// Initializes a dialog service with an optional URI launcher.
        /// </summary>
        /// <param name="owner">The window that owns the dialogs.</param>
        /// <param name="launcher">The URI launcher, or <see langword="null"/> to use the owner's platform launcher.</param>
        internal AvaloniaUnknownSMBusDialogService(Window owner, ILauncher launcher)
        {
            _owner    = owner ?? throw new ArgumentNullException(nameof(owner));
            _launcher = launcher;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Targets the repository that owns the verified SMBus descriptor table.
        /// </summary>
        private const string IssueUrl = $@"https://github.com/{HardwareMonitorUpdateDefaults.RepositoryOwner}/BlackSharp.Driver/issues/new";

        /// <summary>
        /// Owns the browser launcher and dialog presentation.
        /// </summary>
        private readonly Window _owner;

        /// <summary>
        /// Overrides the platform URI launcher when supplied.
        /// </summary>
        private readonly ILauncher _launcher;

        #endregion

        #region Public

        /// <summary>
        /// Shows a notification and lets the user open or copy a prefilled issue link.
        /// </summary>
        /// <param name="args">The detected candidates and system context.</param>
        /// <returns>A task that completes once the dialog and its selected action finish.</returns>
        public async Task ShowAsync(UnknownSMBusCandidatesEventArgs args)
        {
            if (args == null || args.Candidates.Count == 0)
            {
                return;
            }

            var details = string.Join(
                Environment.NewLine,
                args.Candidates.Select(candidate =>
                    $"PCI {candidate.PCIAddress:X8}: {candidate.VendorID:X4}:{candidate.DeviceID:X4}"));

            var buttons     = DialogButton.CreateDefaultButtons(DialogButtons.YesNo);
            var openButton  = buttons.Single(button => button.ButtonType == DialogButtonType.Yes);
            var copyButton  = DialogButton.CreateButton(DialogButtonType.Custom, LanguageResources.UnknownSMBusDialogCopyLink, true);
            var laterButton = buttons.Single(button => button.ButtonType == DialogButtonType.No );

            // Preserve the visual order: open the issue, copy its link and dismiss the notification.
            buttons.Insert(1, copyButton);

            openButton .Content = LanguageResources.UnknownSMBusDialogOpenIssue;
            laterButton.Content = LanguageResources.UnknownSMBusDialogLater;

            laterButton.IsDefault = true;

            var message = string.Format(
                Culture.GetCurrent(),
                LanguageResources.UnknownSMBusDialogMessage,
                details);

            var dialog = new MessageBox(DialogType.Information)
            {
                Title         = LanguageResources.UnknownSMBusDialogTitle,
                Message       = message,
                DialogButtons = buttons
            };

            await dialog.ShowDialog(_owner);

            if (dialog.Result == DialogButtonType.Custom)
            {
                try
                {
                    var clipboard = TopLevel.GetTopLevel(_owner)?.Clipboard
                        ?? throw new InvalidOperationException("The system clipboard is unavailable.");

                    await clipboard.SetTextAsync(CreateIssueUri(args).AbsoluteUri);
                }
                catch (Exception)
                {
                    await ShowErrorAsync(LanguageResources.UnknownSMBusDialogCopyFailed);
                }

                return;
            }

            if (dialog.Result != DialogButtonType.Yes)
            {
                return;
            }

            var launcher = _launcher ?? TopLevel.GetTopLevel(_owner)?.Launcher;

            if (launcher == null || !await launcher.LaunchUriAsync(CreateIssueUri(args)))
            {
                await ShowErrorAsync(LanguageResources.UnknownSMBusDialogLaunchFailed);
            }
        }

        #endregion

        #region Internal

        /// <summary>
        /// Builds an issue draft with controller IDs and the connected systems diagnostic versions.
        /// </summary>
        /// <param name="args">The unknown controllers and the remote system identity.</param>
        /// <returns>The GitHub issue creation URL.</returns>
        internal static Uri CreateIssueUri(UnknownSMBusCandidatesEventArgs args)
        {
            var assembly = Assembly.GetEntryAssembly();

            var version = assembly?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                       ?? assembly?.GetName().Version?.ToString()
                       ?? "unknown";

            var body = new StringBuilder();

            body.AppendLine("Unknown SMBus PCI controller(s):");
            body.AppendLine();
            body.AppendLine("```");

            // Add one diagnostic line with PCI identifiers for each unknown controller.
            foreach (var candidate in args.Candidates)
            {
                body.AppendLine($"SMBus Controller: VendorID: 0x{candidate.VendorID:X4} | DeviceID: 0x{candidate.DeviceID:X4} | PCIAddress: 0x{candidate.PCIAddress:X8}");
            }

            body.AppendLine("```");
            body.AppendLine();

            body.AppendLine("CPU info:");
            body.AppendLine($"- {(string.IsNullOrWhiteSpace(args.CPUModel) ? "not available" : args.CPUModel)}");
            body.AppendLine();

            body.AppendLine("Operating system info:");
            body.AppendLine($"- {(string.IsNullOrWhiteSpace(args.OperatingSystem) ? "not available" : args.OperatingSystem)}");
            body.AppendLine();

            body.AppendLine("MOSAIC info:");
            body.AppendLine($"- Version: {version}");
            body.AppendLine();

            body.AppendLine("Driver info:");
            body.AppendLine($"- Version: {(string.IsNullOrWhiteSpace(args.DriverAssemblyVersion) ? "not available" : args.DriverAssemblyVersion)}");
            body.AppendLine($"- Hash: {args.DriverHash}");

            const string title = "Unknown SMBus controller(s)";

            return new Uri($"{IssueUrl}?title={Uri.EscapeDataString(title)}&body={Uri.EscapeDataString(body.ToString())}");
        }

        #endregion

        #region Private

        /// <summary>
        /// Shows a modal error message owned by the application window.
        /// </summary>
        /// <param name="message">The localized error text.</param>
        /// <returns>A task that completes when the error dialog closes.</returns>
        private Task ShowErrorAsync(string message)
        {
            var dialog = new MessageBox(DialogType.Error)
            {
                Title         = LanguageResources.UnknownSMBusDialogTitle,
                Message       = message,
                DialogButtons = DialogButton.CreateDefaultButtons(DialogButtons.OK)
            };

            return dialog.ShowDialog(_owner);
        }

        #endregion
    }
}
