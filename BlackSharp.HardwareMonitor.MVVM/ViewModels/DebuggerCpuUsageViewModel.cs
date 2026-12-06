// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.MVVM.ComponentModel;
using System.Diagnostics;
using System.Net.Sockets;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Samples the client process and the selected service during an attached debugging session.
    /// </summary>
    public sealed class DebuggerCpuUsageViewModel : ViewModelBase
    {
        #region Fields

        /// <summary>
        /// Interval between debugger checks and CPU samples.
        /// </summary>
        private static readonly TimeSpan s_sampleInterval = TimeSpan.FromSeconds(2);

        /// <summary>
        /// Maximum wait for an optional service CPU sample.
        /// </summary>
        private static readonly TimeSpan s_serviceSampleTimeout = TimeSpan.FromSeconds(1);

        private string _clientCpuUsageText  = string.Empty;
        private string _serviceCpuUsageText = string.Empty;

        /// <summary>
        /// Live or imported session currently selected in the main window.
        /// </summary>
        private HardwareMonitorSessionViewModel _selectedSession;

        /// <summary>
        /// Previous CPU sample from the selected service connection.
        /// </summary>
        private HardwareMonitorProcessCpuSample _previousServiceSample;

        /// <summary>
        /// Generation that identifies the selected service connection during pending requests.
        /// </summary>
        private long _serviceSampleGeneration;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the formatted CPU usage of the client process.
        /// </summary>
        public string ClientCpuUsageText
        {
            get => _clientCpuUsageText;
            private set
            {
                if (SetField(ref _clientCpuUsageText, value))
                {
                    OnPropertyChanged(nameof(IsClientCpuUsageVisible));
                }
            }
        }

        /// <summary>
        /// Gets whether the client process has a displayable CPU usage percentage.
        /// </summary>
        public bool IsClientCpuUsageVisible => ClientCpuUsageText.Length != 0;

        /// <summary>
        /// Gets the formatted CPU usage of the selected service.
        /// </summary>
        internal string ServiceCpuUsageText
        {
            get => _serviceCpuUsageText;
            private set => SetField(ref _serviceCpuUsageText, value);
        }

        #endregion

        #region Internal

        /// <summary>
        /// Calculates the fraction of available CPU time used between two samples.
        /// </summary>
        /// <param name="previous">The previous process sample, if available.</param>
        /// <param name="current">The current process sample.</param>
        /// <returns>The fraction between zero and one, or <see langword="null"/> for unusable samples.</returns>
        internal static double? CalculateUsage(HardwareMonitorProcessCpuSample previous, HardwareMonitorProcessCpuSample current)
        {
            // Reject incomplete samples, counter resets and changes to the available processor count.
            if (previous == null
             || current == null
             || previous.ElapsedTimeTicks < 0
             || current.ElapsedTimeTicks <= previous.ElapsedTimeTicks
             || previous.TotalProcessorTimeTicks < 0
             || current.TotalProcessorTimeTicks < previous.TotalProcessorTimeTicks
             || current.ProcessorCount <= 0
             || current.ProcessorCount != previous.ProcessorCount)
            {
                return null;
            }

            var elapsedTicks       = current.ElapsedTimeTicks - previous.ElapsedTimeTicks;
            var processorTimeTicks = current.TotalProcessorTimeTicks - previous.TotalProcessorTimeTicks;

            return Math.Min(1, processorTimeTicks / ((double)elapsedTicks * current.ProcessorCount));
        }

        /// <summary>
        /// Sets the session used to request service samples.
        /// </summary>
        /// <param name="session">The selected session, or <see langword="null"/> if no session is selected.</param>
        internal void SelectSession(HardwareMonitorSessionViewModel session)
        {
            _selectedSession = session;
            ResetServiceUsage();
        }

        /// <summary>
        /// Clears the selected service's sample and invalidates any pending sample request.
        /// </summary>
        internal void ResetServiceUsage()
        {
            ++_serviceSampleGeneration;

            _previousServiceSample = null;
            ServiceCpuUsageText = string.Empty;
        }

        /// <summary>
        /// Checks debugger attachment and samples CPU usage on the caller's context.
        /// </summary>
        /// <param name="cancellationToken">The main window's lifetime token.</param>
        /// <returns>A task that completes when the main window cancels sampling.</returns>
        internal async Task RunAsync(CancellationToken cancellationToken)
        {
            using var timer = new PeriodicTimer(s_sampleInterval);
            var startTimestamp = Stopwatch.GetTimestamp();

            HardwareMonitorProcessCpuSample previousClientSample = null;

            try
            {
                // Refresh both process readings on timer ticks during an attached debugging session.
                do
                {
                    if (!Debugger.IsAttached)
                    {
                        previousClientSample = null;
                        ClientCpuUsageText = string.Empty;
                        ResetServiceUsage();

                        continue;
                    }

                    var current = new HardwareMonitorProcessCpuSample
                    {
                        TotalProcessorTimeTicks = Environment.CpuUsage.TotalTime.Ticks,
                        ElapsedTimeTicks        = Stopwatch.GetElapsedTime(startTimestamp).Ticks,
                        ProcessorCount          = Environment.ProcessorCount,
                    };

                    ClientCpuUsageText = FormatUsage(CalculateUsage(previousClientSample, current));
                    previousClientSample = current;

                    await UpdateServiceUsageAsync(cancellationToken).ConfigureAwait(true);
                }
                while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(true));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Formats a valid CPU usage fraction with the current culture.
        /// </summary>
        /// <param name="usage">The CPU usage fraction, if available.</param>
        /// <returns>The localized percentage or an empty string.</returns>
        private static string FormatUsage(double? usage)
        {
            return usage?.ToString("P1", Culture.GetCurrent()) ?? string.Empty;
        }

        /// <summary>
        /// Updates CPU usage for the selected live service connection.
        /// </summary>
        /// <param name="cancellationToken">The main window's lifetime token.</param>
        /// <returns>A task that completes when the sample is processed or the request expires.</returns>
        private async Task UpdateServiceUsageAsync(CancellationToken cancellationToken)
        {
            var session = _selectedSession;
            if (session is not { IsLive: true, IsConnected: true }
             || session.Client is not IHardwareMonitorProcessDiagnosticsClient diagnostics
             || session.Client is not IHardwareMonitorCapabilitiesClient capabilities
             || capabilities.Capabilities?.SupportsServiceProcessCpuSampling != true)
            {
                ResetServiceUsage();

                return;
            }

            var generation = _serviceSampleGeneration;
            using var requestCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            requestCancellation.CancelAfter(s_serviceSampleTimeout);

            HardwareMonitorProcessCpuSample current;
            try
            {
                current = await diagnostics.GetServiceProcessCpuSampleAsync(requestCancellation.Token).ConfigureAwait(true);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                current = null;
            }
            catch (Exception exception) when (exception is IOException or InvalidOperationException or NotSupportedException
                or TimeoutException or InvalidDataException or SocketException)
            {
                current = null;
            }

            // Ignore samples from an earlier connection or a debugging session that has ended.
            if (generation != _serviceSampleGeneration || cancellationToken.IsCancellationRequested || !Debugger.IsAttached)
            {
                return;
            }

            ServiceCpuUsageText = FormatUsage(CalculateUsage(_previousServiceSample, current));
            _previousServiceSample = current;
        }

        #endregion
    }
}
