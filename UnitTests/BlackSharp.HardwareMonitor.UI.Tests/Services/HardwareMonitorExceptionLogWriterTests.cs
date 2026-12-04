// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.UI.Services;

namespace BlackSharp.HardwareMonitor.UI.Tests.Services
{
    /// <summary>
    /// Verifies the application's persistent crash diagnostics.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorExceptionLogWriterTests
    {
        #region Public

        /// <summary>
        /// Verifies that one log retains handled, terminating and non-exception failure details.
        /// </summary>
        [TestMethod]
        public void FaultsAppendTheirFullDetailsToOneLog()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory();

            try
            {
                var writer = new HardwareMonitorExceptionLogWriter(directory.FullName);
                var fault = new InvalidOperationException("Connection startup failed.", new IOException("Connection timed out."));

                // Act
                writer.WriteException("Connection", fault);
                writer.WriteUnhandledException("Main window", new InvalidOperationException("Binding failed."), true);
                writer.WriteUnhandledException("Dispatcher", (object)"Unexpected failure payload", false);

                // Assert
                var path = directory.GetFiles("*_Log.txt").Single().FullName;
                var text = File.ReadAllText(path);
                StringAssert.Contains(text, "Handled exception");
                StringAssert.Contains(text, "Source: Connection");
                StringAssert.Contains(text, "System.IO.IOException: Connection timed out.");
                StringAssert.Contains(text, "Source: Main window" + Environment.NewLine + "IsTerminating: True");
                StringAssert.Contains(text, "System.InvalidOperationException: Binding failed.");
                StringAssert.Contains(text, "Source: Dispatcher" + Environment.NewLine + "IsTerminating: False");
                StringAssert.Contains(text, "Unexpected failure payload");
            }
            finally
            {
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that an inaccessible log directory does not replace the original fault.
        /// </summary>
        [TestMethod]
        public void LogPathBlockedByFileDoesNotThrowOrOverwriteIt()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory();

            try
            {
                var blockedPath = Path.Combine(directory.FullName, "blocked.txt");
                File.WriteAllText(blockedPath, "unrelated");
                var writer = new HardwareMonitorExceptionLogWriter(blockedPath);

                // Act
                writer.WriteUnhandledException("Test", new InvalidOperationException("Original failure."), true);

                // Assert
                Assert.AreEqual("unrelated", File.ReadAllText(blockedPath));
                Assert.HasCount(1, directory.GetFiles());
            }
            finally
            {
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Verifies concurrent failures retain their own source, exception information and stack in one log entry.
        /// </summary>
        [TestMethod]
        public void ConcurrentFailuresKeepTheirMessagesAndStacksInSeparateEntries()
        {
            // Arrange
            const int entryCount = 8;
            var directory = Directory.CreateTempSubdirectory();

            try
            {
                var writer = new HardwareMonitorExceptionLogWriter(directory.FullName);

                // Act
                Parallel.For(0, entryCount, index =>
                {
                    writer.WriteException($"Connection #{index}", CaptureFault(index));
                });

                // Assert
                var file = directory.GetFiles("*_Log.txt").Single().FullName;
                var entries = File.ReadAllText(file).Split("Handled exception" + Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
                Assert.HasCount(entryCount, entries);

                // Match each submitted connection to one entry with its message and captured stack.
                for (int index = 0; index < entryCount; index++)
                {
                    var entry = entries.Single(item => item.Contains($"Source: Connection #{index}" + Environment.NewLine, StringComparison.Ordinal));
                    StringAssert.Contains(entry, $"System.InvalidOperationException: Connection #{index} failed.");
                    StringAssert.Contains(entry, $"System.IO.IOException: Transport #{index} closed.");
                    StringAssert.Contains(entry, nameof(CaptureFault));
                }
            }
            finally
            {
                directory.Delete(true);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Captures a failure with its call site and a nested transport exception.
        /// </summary>
        /// <param name="index">The connection number in the exception messages.</param>
        /// <returns>The captured failure.</returns>
        private static Exception CaptureFault(int index)
        {
            try
            {
                throw new InvalidOperationException($"Connection #{index} failed.", new IOException($"Transport #{index} closed."));
            }
            catch (InvalidOperationException exception)
            {
                return exception;
            }
        }

        #endregion
    }
}
