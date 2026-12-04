// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Extensions;
using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.CommandLine;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Security;
using System.Globalization;

namespace BlackSharp.HardwareMonitor.Updater.Services
{
    /// <summary>
    /// Parses platform data into updater argument values.
    /// </summary>
    internal static class UpdaterArgumentParser
    {
        #region Public

        /// <summary>
        /// Builds the arguments for the updater copy that applies the release.
        /// </summary>
        /// <param name="options">The parsed arguments from the original invocation.</param>
        /// <returns>The argument values for the self-update invocation.</returns>
        /// <exception cref="InvalidOperationException">The calling application's directory is missing.</exception>
        public static IReadOnlyList<string> CreateSelfUpdateArguments(UpdaterArguments options)
        {
            var directory = Path.GetDirectoryName(options.CallingApplicationPath);

            if (string.IsNullOrWhiteSpace(directory))
            {
                throw new InvalidOperationException("Calling application directory could not be determined.");
            }

            List<string> arguments =
            [
                $"{UpdateCommandLine.CallingApplicationArg}={options.CallingApplicationPath}",
                $"{UpdateCommandLine.CallingProcessIDArg}={options.CallingProcessID?.ToString(CultureInfo.InvariantCulture)}",
                $"{UpdateCommandLine.LanguageArg}={options.Language}",
                UpdateCommandLine.StartSelfUpdateArg,
                $"{UpdateCommandLine.SourceDirectoryArg}={directory}",
            ];

            if (!string.IsNullOrWhiteSpace(options.RemoteUpdateJobID))
            {
                arguments.Add($"{UpdateCommandLine.RemoteUpdateJobIDArg}={options.RemoteUpdateJobID}");
                arguments.Add($"{UpdateCommandLine.RemoteUpdateStatusPathArg}={options.RemoteUpdateStatusPath}");
                arguments.Add($"{UpdateCommandLine.RemoteUpdateCancellationPathArg}={options.RemoteUpdateCancellationPath}");
            }

            if (options.Repair)
            {
                arguments.Add(UpdateCommandLine.RepairArg);
            }

            if (options.SkipUserOptOut)
            {
                arguments.Add(UpdateCommandLine.SkipUserOptOutArg);
            }

            if (options.SignatureVerification.Enabled)
            {
                arguments.Add(UpdateCommandLine.VerifySignaturesArg);

                // The parser reads one value per argument name and accepts comma-separated thumbprints.
                if (options.SignatureVerification.TrustedThumbprints.Count > 0)
                {
                    arguments.Add($"{UpdateCommandLine.TrustedThumbprintArg}={string.Join(',', options.SignatureVerification.TrustedThumbprints)}");
                }

                if (!string.IsNullOrWhiteSpace(options.SignatureVerification.TrustedPublisherSubject))
                {
                    arguments.Add($"{UpdateCommandLine.TrustedPublisherArg}={options.SignatureVerification.TrustedPublisherSubject}");
                }
            }

            return arguments;
        }

        /// <summary>
        /// Processes parse for the updater argument component.
        /// </summary>
        /// <param name="args">The args used by the operation.</param>
        /// <returns>The value produced by parse.</returns>
        public static UpdaterArguments Parse(IReadOnlyList<string> args)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            var flags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Accept both key=value arguments and standalone mode flags; names remain case-insensitive.
            foreach (var arg in args ?? Array.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(arg))
                {
                    continue;
                }

                var separatorIndex = arg.IndexOf('=');

                if (separatorIndex > 0)
                {
                    values[arg[..separatorIndex]] = TrimArgumentValue(arg[(separatorIndex + 1)..]);
                }
                else
                {
                    flags.Add(arg);
                }
            }

            // Centralize normalization here so updater services receive a complete, typed command model.
            return new UpdaterArguments
            {
                CallingApplicationPath         = values.GetValueOrDefault(UpdateCommandLine.CallingApplicationArg, string.Empty),
                CallingProcessID               = TryParseProcessID(values.GetValueOrDefault(UpdateCommandLine.CallingProcessIDArg)),
                Language                       = Culture.Normalize(values.GetValueOrDefault(UpdateCommandLine.LanguageArg        )),
                Mode                           = GetMode(flags),
                SignatureVerification          = CreateSignatureVerificationOptions(values, flags),
                SourceDirectory                = values.GetValueOrDefault(UpdateCommandLine.SourceDirectoryArg             , string.Empty),
                RemoteUpdateJobID              = values.GetValueOrDefault(UpdateCommandLine.RemoteUpdateJobIDArg           , string.Empty),
                RemoteUpdateStatusPath         = values.GetValueOrDefault(UpdateCommandLine.RemoteUpdateStatusPathArg      , string.Empty),
                RemoteUpdateCancellationPath   = values.GetValueOrDefault(UpdateCommandLine.RemoteUpdateCancellationPathArg, string.Empty),
                UserCancellationTimeoutSeconds = GetUserCancellationTimeout(values),
                SkipUserOptOut                 = flags.Contains(UpdateCommandLine.SkipUserOptOutArg),
                Repair                         = flags.Contains(UpdateCommandLine.RepairArg        ),
            };
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates signature verification options.
        /// </summary>
        /// <param name="values">The values used by the operation.</param>
        /// <param name="flags">The flags used by the operation.</param>
        /// <returns>A new signature verification options instance.</returns>
        private static SignatureVerificationOptions CreateSignatureVerificationOptions(
            IReadOnlyDictionary<string, string> values,
            IReadOnlySet<string> flags)
        {
            var enabled = flags.Contains(UpdateCommandLine.VerifySignaturesArg);

            // An explicit boolean value overrides the presence-only flag for scripted launchers.
            if (values.TryGetValue(UpdateCommandLine.VerifySignaturesArg, out var value))
            {
                enabled = value.EqualsAny(StringComparison.OrdinalIgnoreCase, "true", "1", "yes");
            }

            var thumbprints = values.TryGetValue(UpdateCommandLine.TrustedThumbprintArg, out var trustedThumbprint)
                ? trustedThumbprint
                    .Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .ToArray()
                : Array.Empty<string>();

            return new SignatureVerificationOptions
            {
                Enabled = enabled,
                TrustedPublisherSubject = values.GetValueOrDefault(UpdateCommandLine.TrustedPublisherArg, string.Empty),
                TrustedThumbprints = thumbprints,
            };
        }

        /// <summary>
        /// Retrieves mode.
        /// </summary>
        /// <param name="flags">The flags used by the operation.</param>
        /// <returns>The requested mode.</returns>
        private static UpdaterLaunchMode GetMode(IReadOnlySet<string> flags)
        {
            // More specialized modes take precedence when a caller accidentally supplies multiple start flags.
            if (flags.Contains(UpdateCommandLine.StartRemoteUpdateArg))
            {
                return UpdaterLaunchMode.StartRemoteUpdate;
            }

            if (flags.Contains(UpdateCommandLine.StartSelfUpdateArg))
            {
                return UpdaterLaunchMode.StartSelfUpdate;
            }

            if (flags.Contains(UpdateCommandLine.StartUpdateArg))
            {
                return UpdaterLaunchMode.StartUpdate;
            }

            return UpdaterLaunchMode.Manual;
        }

        /// <summary>
        /// Retrieves user cancellation timeout.
        /// </summary>
        /// <param name="values">The values used by the operation.</param>
        /// <returns>The requested user cancellation timeout.</returns>
        private static int GetUserCancellationTimeout(IReadOnlyDictionary<string, string> values)
        {
            return values.TryGetValue(UpdateCommandLine.UserCancellationTimeoutArg, out var value)
                && int.TryParse(value, out var timeout)
                    ? Math.Clamp(timeout, 5, 300)
                    : 30;
        }

        /// <summary>
        /// Processes trim argument value for the updater argument component.
        /// </summary>
        /// <param name="value">The value to use for trim argument value.</param>
        /// <returns>The value produced by trim argument value.</returns>
        private static string TrimArgumentValue(string value)
        {
            return value?.Trim().Trim('"') ?? string.Empty;
        }

        /// <summary>
        /// Attempts to parse process ID.
        /// </summary>
        /// <param name="value">The value to use for try parse process ID.</param>
        /// <returns>The value produced by try parse process ID.</returns>
        private static int? TryParseProcessID(string value)
        {
            return int.TryParse(value, out var processID)
                ? processID
                : null;
        }

        #endregion
    }
}
