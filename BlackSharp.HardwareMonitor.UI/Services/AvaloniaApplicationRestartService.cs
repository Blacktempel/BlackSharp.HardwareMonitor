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
        public bool TryRestartForFullReset()
        {
            return TryStartReplacement();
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
        /// <returns>The replacement process command.</returns>
        internal static ProcessStartInfo BuildReplacementStartInfo(
            string processPath, string directory, int processID, IReadOnlyList<string> arguments)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName         = processPath,
                UseShellExecute  = true,
                WorkingDirectory = directory,
            };

            startInfo.ArgumentList.Add(HardwareMonitorFullReset.ResetParentProcessArgument);
            startInfo.ArgumentList.Add(processID.ToString(System.Globalization.CultureInfo.InvariantCulture));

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
        /// Starts a replacement process with the full reset marker and the original arguments.
        /// </summary>
        /// <returns>Whether the replacement process was started.</returns>
        private static bool TryStartReplacement()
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
                    Environment.GetCommandLineArgs());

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
