// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.Logging;

namespace BlackSharp.HardwareMonitor.StreamDeck.Tests.Logging
{
    /// <summary>
    /// Verifies plugin log output and file rotation in an isolated directory.
    /// </summary>
    [TestClass]
    public sealed class PluginLoggerTests
    {
        #region Public

        /// <summary>
        /// Verifies message filtering, severity prefixes, exception logging, disposal, and rotation.
        /// </summary>
        [TestMethod]
        public void LoggerWritesAndRotatesAnIsolatedLogFile()
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), "BlackSharp-StreamDeck-" + Guid.NewGuid().ToString("N"));
            var path      = Path.Combine(directory, "plugin.log");

            // Act and assert
            try
            {
                using (var logger = new PluginLogger(path))
                {
                    logger.Write(null);
                    logger.Write(" ");
                    logger.Information("Started");
                    logger.Warning("Warning");
                    logger.WriteException("Without exception", null);
                    logger.WriteException("With exception", new InvalidOperationException("Expected"));
                }

                var contents = File.ReadAllText(path);

                StringAssert.Contains(contents, "[INFO] [StreamDeck] Started");
                StringAssert.Contains(contents, "[WARN] [StreamDeck] Warning");
                StringAssert.Contains(contents, "Without exception");
                StringAssert.Contains(contents, "System.InvalidOperationException");
                StringAssert.Contains(contents, "Expected");

                var disposed = new PluginLogger(path);

                disposed.Dispose();
                disposed.Dispose();
                disposed.Write("Ignored");

                File.WriteAllBytes(path, new byte[2 * 1024 * 1024]);

                using (var rotated = new PluginLogger(path))
                {
                    rotated.Write("Current");
                }

                Assert.IsTrue(File.Exists(path + ".1"));

                StringAssert.Contains(File.ReadAllText(path), "Current");

                Assert.ThrowsExactly<ArgumentException>(() => new PluginLogger(null));
                Assert.ThrowsExactly<ArgumentException>(() => new PluginLogger(" "));
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        #endregion
    }
}
