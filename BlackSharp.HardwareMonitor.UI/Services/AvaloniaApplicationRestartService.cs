// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using BlackSharp.HardwareMonitor.Localization.Resources;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.MVVM.Dialogs;
using BlackSharp.MVVM.Dialogs.Enums;
using BlackSharp.UI.Avalonia.Windows.Dialogs;
using BlackSharp.UI.Avalonia.Windows.Dialogs.Enums;
using System.Diagnostics;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Provides the avalonia application restart service implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class AvaloniaApplicationRestartService : IApplicationRestartService
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="AvaloniaApplicationRestartService"/> class.
        /// </summary>
        /// <param name="owner">The owner used by the operation.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="owner"/> is <see langword="null"/>.
        /// </exception>
        public AvaloniaApplicationRestartService(Window owner)
        {
            _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the owner state associated with this instance.
        /// </summary>
        private readonly Window _owner;

        #endregion

        #region Public

        /// <inheritdoc/>
        public async Task<bool> ConfirmRestartAsync()
        {
            var laterButton   = DialogButton.CreateButton(DialogButtonType.No, Resources.RestartLater, true);
            var restartButton = DialogButton.CreateButton(DialogButtonType.Yes, Resources.RestartNow, true);

            laterButton.IsDefault = true;

            var messageBox = new MessageBox(DialogType.Confirmation)
            {
                Title         = Resources.RestartRequiredTitle,
                Message       = Resources.LanguageRestartMessage,
                DialogButtons = new[] { laterButton, restartButton },
                Width         = 480,
                Height        = double.NaN,
                MinHeight     = 0,
                SizeToContent = SizeToContent.Height,
                CanResize     = false,
            };

            await messageBox.ShowDialog(_owner);

            return messageBox.Result == DialogButtonType.Yes;
        }

        /// <inheritdoc/>
        public async Task<bool> ConfirmFullResetAsync()
        {
            var buttons  = DialogButton.CreateDefaultButtons(DialogButtons.YesNo);
            var noButton = buttons.Single(button => button.ButtonType == DialogButtonType.No);

            noButton.IsDefault = true;

            var messageBox = new MessageBox(DialogType.Confirmation)
            {
                Title         = Resources.FullResetHeader,
                Message       = Resources.FullResetConfirmation,
                DialogButtons = buttons,
            };

            // Settings is already modal; the confirmation must be modal to that window.
            await messageBox.ShowDialog(_owner);

            return messageBox.Result == DialogButtonType.Yes;
        }

        /// <inheritdoc/>
        public bool TryRestart()
        {
            return TryStartReplacement(false);
        }

        /// <inheritdoc/>
        public bool TryRestartForFullReset()
        {
            return TryStartReplacement(true);
        }

        #endregion

        #region Internal

        /// <summary>
        /// Builds the replacement command with the original arguments and optional reset marker.
        /// </summary>
        /// <param name="processPath">The current executable path.</param>
        /// <param name="directory">The application directory.</param>
        /// <param name="processID">The running process identifier.</param>
        /// <param name="arguments">The original command line including its executable.</param>
        /// <param name="fullReset">Whether the replacement should perform a full reset.</param>
        /// <returns>The replacement process command.</returns>
        internal static ProcessStartInfo BuildReplacementStartInfo(
            string processPath, string directory, int processID, IReadOnlyList<string> arguments, bool fullReset)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName         = processPath,
                UseShellExecute  = true,
                WorkingDirectory = directory,
            };

            if (fullReset)
            {
                startInfo.ArgumentList.Add(HardwareMonitorFullReset.ResetParentProcessArgument);
                startInfo.ArgumentList.Add(processID.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }

            // Copy the original user arguments, excluding the command-line executable.
            for (int index = 1; index < arguments.Count; ++index)
            {
                startInfo.ArgumentList.Add(arguments[index]);
            }

            return startInfo;
        }

        #endregion

        #region Private

        /// <summary>
        /// Starts a replacement with the original arguments and optionally requests a full reset.
        /// </summary>
        /// <param name="fullReset">Whether the replacement must delete local data after this process exits.</param>
        /// <returns>Whether the replacement process was started.</returns>
        private static bool TryStartReplacement(bool fullReset)
        {
            // Restart only classic desktop lifetimes with a known executable path. Preserve the
            // original command line when launching the replacement process.
            if (Application.Current?.ApplicationLifetime is not
                IClassicDesktopStyleApplicationLifetime desktop
             || string.IsNullOrWhiteSpace(Environment.ProcessPath))
            {
                return false;
            }

            try
            {
                var startInfo = BuildReplacementStartInfo(
                    Environment.ProcessPath,
                    AppContext.BaseDirectory,
                    Environment.ProcessId,
                    Environment.GetCommandLineArgs(),
                    fullReset);

                using var process = Process.Start(startInfo);

                if (process == null)
                {
                    return false;
                }

                desktop.Shutdown(0);

                return true;
            }
            catch
            {
                return false;
            }
        }

        #endregion
    }
}
