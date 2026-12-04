// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Provides the hardware monitor unhandled exception handler implementation used by the hardware monitoring system.
    /// </summary>
    internal sealed class HardwareMonitorUnhandledExceptionHandler : IDisposable
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="HardwareMonitorUnhandledExceptionHandler"/> class.
        /// </summary>
        /// <param name="desktop">The desktop used by the operation.</param>
        /// <param name="logWriter">The log writer used by the operation.</param>
        /// <param name="terminatingCleanup">The terminating cleanup used by the operation.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="desktop"/> is <see langword="null"/>.
        /// </exception>
        public HardwareMonitorUnhandledExceptionHandler(
            IControlledApplicationLifetime desktop,
            HardwareMonitorExceptionLogWriter logWriter,
            Action terminatingCleanup)
        {
            _desktop   = desktop   ?? throw new ArgumentNullException(nameof(desktop  ));
            _logWriter = logWriter ?? throw new ArgumentNullException(nameof(logWriter));

            _terminatingCleanup = terminatingCleanup;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the desktop state associated with this instance.
        /// </summary>
        private readonly IControlledApplicationLifetime _desktop;

        /// <summary>
        /// Stores the log writer state associated with this instance.
        /// </summary>
        private readonly HardwareMonitorExceptionLogWriter       _logWriter;

        /// <summary>
        /// Stores the terminating cleanup state associated with this instance.
        /// </summary>
        private readonly Action                                  _terminatingCleanup;

        /// <summary>
        /// Stores the disposed state associated with this instance.
        /// </summary>
        private bool _disposed;

        /// <summary>
        /// Stores the shutdown requested state associated with this instance.
        /// </summary>
        private int  _shutdownRequested;

        #endregion

        #region Public

        /// <summary>
        /// Processes attach for the hardware monitor unhandled exception handler component.
        /// </summary>
        public void Attach()
        {
            Dispatcher.UIThread.UnhandledException     += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += OnAppDomainUnhandledException;
            TaskScheduler.UnobservedTaskException      += OnUnobservedTaskException;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            Dispatcher.UIThread.UnhandledException     -= OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException -= OnAppDomainUnhandledException;
            TaskScheduler.UnobservedTaskException      -= OnUnobservedTaskException;
        }

        #endregion

        #region Private

        /// <summary>
        /// Handles app domain unhandled exception notifications and updates the associated state.
        /// </summary>
        /// <param name="sender">The object that raised the event.</param>
        /// <param name="e">The data associated with the event.</param>
        private void OnAppDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            _logWriter.WriteUnhandledException(
                "AppDomain.CurrentDomain.UnhandledException",
                e.ExceptionObject,
                e.IsTerminating);

            if (e.IsTerminating)
            {
                TryRunTerminatingCleanup();
            }

            RequestShutdown(1);
        }

        /// <summary>
        /// Handles dispatcher unhandled exception notifications and updates the associated state.
        /// </summary>
        /// <param name="sender">The object that raised the event.</param>
        /// <param name="e">The data associated with the event.</param>
        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            _logWriter.WriteUnhandledException("Dispatcher.UIThread.UnhandledException", e.Exception, false);

            e.Handled = true;

            RequestShutdown(1);
        }

        /// <summary>
        /// Handles unobserved task exception notifications and updates the associated state.
        /// </summary>
        /// <param name="sender">The object that raised the event.</param>
        /// <param name="e">The data associated with the event.</param>
        private void OnUnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs e)
        {
            _logWriter.WriteUnhandledException("TaskScheduler.UnobservedTaskException", e.Exception, false);

            e.SetObserved();

            RequestShutdown(1);
        }

        /// <summary>
        /// Processes request shutdown for the hardware monitor unhandled exception handler component.
        /// </summary>
        /// <param name="exitCode">The exit code used by the operation.</param>
        private void RequestShutdown(int exitCode)
        {
            Environment.ExitCode = exitCode;

            if (Interlocked.Exchange(ref _shutdownRequested, 1) != 0)
            {
                return;
            }

            try
            {
                if (Dispatcher.UIThread.CheckAccess())
                {
                    _desktop.Shutdown(exitCode);

                    return;
                }

                Dispatcher.UIThread.Post(() => _desktop.Shutdown(exitCode));
            }
            catch
            {
                Environment.ExitCode = exitCode;
            }
        }

        /// <summary>
        /// Attempts to run terminating cleanup.
        /// </summary>
        private void TryRunTerminatingCleanup()
        {
            try
            {
                _terminatingCleanup?.Invoke();
            }
            catch
            {
                // Fatal exception cleanup is best-effort.
            }
        }

        #endregion
    }
}
