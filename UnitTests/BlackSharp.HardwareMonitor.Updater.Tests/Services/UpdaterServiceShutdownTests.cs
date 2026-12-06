// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Updater.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;

namespace BlackSharp.HardwareMonitor.Updater.Tests.Services
{
    /// <summary>
    /// Verifies the updater's local shutdown protocol and service port selection.
    /// </summary>
    [TestClass]
    public sealed class UpdaterServiceShutdownTests
    {
        #region Public

        /// <summary>
        /// Verifies that the updater sends a shutdown request and accepts its matching success response.
        /// </summary>
        [TestMethod]
        public async Task ShutdownAcceptsSuccessfulReplyWithMatchingRequestID()
        {
            // Arrange
            using var stream = await CreateShutdownStreamAsync(2, HardwareMonitorCommandResult.Successful());

            // Act
            await UpdaterServiceShutdown.RequestShutdownAsync(stream, CancellationToken.None);

            // Assert
            Assert.AreEqual(stream.Length, stream.Position);
            stream.Position = 0;

            var request = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, CancellationToken.None);
            Assert.IsTrue(request is ShutdownServiceProtocolMessage { RequestID: 2 });
        }

        /// <summary>
        /// Verifies that the updater reports a service's refusal and retains the reason.
        /// </summary>
        [TestMethod]
        public async Task ShutdownReportsTheServiceRefusal()
        {
            // Arrange
            const string reason = "The service is busy.";
            using var stream = await CreateShutdownStreamAsync(2, HardwareMonitorCommandResult.Failed(reason));

            // Act
            var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                () => UpdaterServiceShutdown.RequestShutdownAsync(stream, CancellationToken.None));

            // Assert
            StringAssert.Contains(exception.Message, "did not accept the shutdown request");
            StringAssert.Contains(exception.Message, reason);
        }

        /// <summary>
        /// Verifies that a successful response for another request does not acknowledge shutdown.
        /// </summary>
        [TestMethod]
        public async Task ShutdownRejectsSuccessfulReplyWithDifferentRequestID()
        {
            // Arrange
            using var stream = await CreateShutdownStreamAsync(3, HardwareMonitorCommandResult.Successful());

            // Act
            var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                () => UpdaterServiceShutdown.RequestShutdownAsync(stream, CancellationToken.None));

            // Assert
            StringAssert.Contains(exception.Message, "did not accept the shutdown request");
        }

        /// <summary>
        /// Verifies that service settings can select a port or leave the default in effect.
        /// </summary>
        /// <param name="json">The settings JSON, or null to leave the settings file absent.</param>
        /// <param name="expectedPort">The expected service port.</param>
        [TestMethod]
        [DataRow(null, HardwareMonitorProtocolDefaults.Port)]
        [DataRow("{}", HardwareMonitorProtocolDefaults.Port)]
        [DataRow("""{"Port":49010}""", 49010)]
        public void ReadsPortFromServiceSettingsOrUsesDefault(string json, int expectedPort)
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory();

            try
            {
                if (json != null)
                {
                    File.WriteAllText(HardwareMonitorConfigurationPaths.GetServiceSettingsPath(directory.FullName), json);
                }

                // Act
                var port = UpdaterServiceShutdown.ReadServicePort(directory.FullName);

                // Assert
                Assert.AreEqual(expectedPort, port);
            }
            finally
            {
                directory.Delete(true);
            }
        }

        /// <summary>
        /// Verifies that out-of-range or nonnumeric ports are rejected.
        /// </summary>
        /// <param name="json">The settings JSON that contains an invalid port.</param>
        [TestMethod]
        [DataRow("""{"Port":0}""")]
        [DataRow("""{"Port":65536}""")]
        [DataRow("""{"Port":"49010"}""")]
        public void RejectsInvalidServicePort(string json)
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory();

            try
            {
                File.WriteAllText(HardwareMonitorConfigurationPaths.GetServiceSettingsPath(directory.FullName), json);

                // Act
                var exception = Assert.ThrowsExactly<InvalidDataException>(
                    () => UpdaterServiceShutdown.ReadServicePort(directory.FullName));

                // Assert
                StringAssert.Contains(exception.Message, "port is invalid");
            }
            finally
            {
                directory.Delete(true);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a stream with a reserved request frame and a scripted command response.
        /// </summary>
        /// <param name="responseID">The request identifier included in the response.</param>
        /// <param name="result">The simulated shutdown command result.</param>
        /// <returns>The in-memory stream positioned at the reserved request frame.</returns>
        private static async Task<MemoryStream> CreateShutdownStreamAsync(long responseID, HardwareMonitorCommandResult result)
        {
            using var request = new MemoryStream();

            await HardwareMonitorProtocolStream.WriteMessageAsync(
                request, new ShutdownServiceProtocolMessage { RequestID = 2 }, CancellationToken.None);

            var stream = new MemoryStream();

            // Reserve zero-filled bytes for the outgoing request. Append the reply at the next frame boundary.
            stream.SetLength(request.Length);
            stream.Position = request.Length;

            await HardwareMonitorProtocolStream.WriteMessageAsync(
                stream, new CommandResultProtocolMessage { RequestID = responseID, Result = result }, CancellationToken.None);

            stream.Position = 0;

            return stream;
        }

        #endregion
    }
}
