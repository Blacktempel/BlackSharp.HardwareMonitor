// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Threading;
using BlackSharp.HardwareMonitor.UI.Services;

namespace BlackSharp.HardwareMonitor.UI.Tests.Services
{
    /// <summary>
    /// Verifies the dispatcher exception handler's log output and desktop shutdown request.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class HardwareMonitorUnhandledExceptionHandlerTests
    {
        #region Public

        /// <summary>
        /// Verifies that the dispatcher handles and logs each exception but requests desktop shutdown only once.
        /// </summary>
        [TestMethod]
        public async Task DispatcherLogsBothFailuresAndRequestsShutdownOnce()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory();

            try
            {
                await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

                await session.Dispatch(() =>
                {
                    // Arrange
                    using var desktop = new RecordedLifetime();
                    var exitCode = Environment.ExitCode;

                    try
                    {
                        using var handler = new HardwareMonitorUnhandledExceptionHandler(
                            desktop,
                            new HardwareMonitorExceptionLogWriter(directory.FullName),
                            null);
                        handler.Attach();

                        // Act
                        Dispatcher.UIThread.Post(
                            () => throw new InvalidOperationException("First scripted dispatcher failure."), DispatcherPriority.Send);
                        Dispatcher.UIThread.Post(
                            () => throw new InvalidOperationException("Second scripted dispatcher failure."), DispatcherPriority.Send);
                        Dispatcher.UIThread.RunJobs(DispatcherPriority.Send);

                        // Assert
                        Assert.AreEqual(1, desktop.ExitCodes.Single());
                        Assert.AreEqual(1, Environment.ExitCode);
                    }
                    finally
                    {
                        Environment.ExitCode = exitCode;
                    }
                }, CancellationToken.None);

                // Assert
                var path = directory.GetFiles("*_Log.txt").Single().FullName;
                var text = File.ReadAllText(path);
                StringAssert.Contains(text, "Source: Dispatcher.UIThread.UnhandledException");
                StringAssert.Contains(text, "IsTerminating: False");
                StringAssert.Contains(text, "First scripted dispatcher failure.");
                StringAssert.Contains(text, "Second scripted dispatcher failure.");
                Assert.IsLessThan(
                    text.IndexOf("Second scripted dispatcher failure.", StringComparison.Ordinal),
                    text.IndexOf("First scripted dispatcher failure.", StringComparison.Ordinal));
            }
            finally
            {
                directory.Delete(true);
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Records requests to shut down the simulated desktop lifetime.
        /// </summary>
        private sealed class RecordedLifetime : ClassicDesktopStyleApplicationLifetime, IControlledApplicationLifetime
        {
            #region Properties

            /// <summary>
            /// Gets the shutdown codes recorded in invocation order.
            /// </summary>
            public List<int> ExitCodes { get; } = new();

            #endregion

            #region Public

            /// <inheritdoc/>
            void IControlledApplicationLifetime.Shutdown(int exitCode)
            {
                ExitCodes.Add(exitCode);
            }

            #endregion
        }

        #endregion
    }
}
