// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Security.Windows;
using BlackSharp.HardwareMonitor.StreamDeck.Connections;
using BlackSharp.HardwareMonitor.StreamDeck.Logging;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.StreamDeck.Tests.Connections
{
    /// <summary>
    /// Verifies the deterministic state management surrounding a live connection session.
    /// </summary>
    [TestClass]
    public sealed class ConnectionSessionTests
    {
        #region Public

        /// <summary>
        /// Verifies active warning state comparisons and detection of rules absent from the cache.
        /// </summary>
        [TestMethod]
        public void WarningRuleStateDetectsChangesAndUnknownDefinitions()
        {
            // Arrange
            var rules = new[] { new SensorWarningRule { ID = "known" } };

            // Act
            var same           = ConnectionSession.HaveSameActiveRuleIDs(["known", "other"], ["OTHER", "KNOWN"]);
            var changed        = ConnectionSession.HaveSameActiveRuleIDs(["known"], ["other"]);
            var differentCount = ConnectionSession.HaveSameActiveRuleIDs(["known"], Array.Empty<string>());
            var empty          = ConnectionSession.HaveSameActiveRuleIDs(Array.Empty<string>(), Array.Empty<string>());

            var known   = ConnectionSession.HasUnknownActiveRuleIDs(["KNOWN"], rules);
            var unknown = ConnectionSession.HasUnknownActiveRuleIDs(["known", "new"], rules);

            // Assert
            Assert.IsTrue(same);
            Assert.IsTrue(empty);
            Assert.IsFalse(changed);
            Assert.IsFalse(differentCount);
            Assert.IsFalse(known);
            Assert.IsTrue(unknown);
        }

        /// <summary>
        /// Verifies detached profiles, snapshot publication, client construction, sanitization, and disposal.
        /// </summary>
        [TestMethod]
        public async Task SessionMaintainsDetachedStateAroundTheNetworkWorker()
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), "BlackSharp-StreamDeck-" + Guid.NewGuid().ToString("N"));

            // Act
            try
            {
                using var logger = new PluginLogger(Path.Combine(directory, "plugin.log"));

                var profile = new ConnectionProfile
                {
                    ID                              = "remote",
                    Name                            = "Remote",
                    Host                            = "example.test",
                    Port                            = 12345,
                    UseTLS                          = true,
                    AllowUntrustedServerCertificate = true,
                    ProtectedAuthenticationToken    = WindowsDataProtector.Protect("token"),
                };

                var clientFactory = new TestConnectionClientFactory();
                var client        = clientFactory.RemoteClient;

                using var session = new ConnectionSession(profile, logger, clientFactory);

                profile.Name = "Changed";

                Assert.AreEqual("Remote", session.Profile.Name);

                Assert.AreSame(ConnectionSnapshot.Empty, session.Current);

                var snapshots = new List<ConnectionSnapshotEventArgs>();
                var warningRule = new SensorWarningRule
                {
                    ID         = "warning",
                    HardwareID = "hardware",
                    SensorID   = "sensor",
                };
                var activeWarningRuleIDs = new List<string> { warningRule.ID };

                session.SnapshotChanged += (_, eventArgs) => snapshots.Add(eventArgs);

                session.Publish(
                    ConnectionState.Connected,
                    new HardwareMonitorSnapshot { SnapshotRevision = 7 },
                    "message",
                    [warningRule],
                    activeWarningRuleIDs);

                warningRule.SensorID = "changed";
                activeWarningRuleIDs.Clear();

                session.Publish(ConnectionState.Error, null, null);

                // Assert
                Assert.HasCount(2, snapshots);

                Assert.AreEqual("remote", snapshots[0].ProfileID);
                Assert.AreEqual("sensor", snapshots[0].Snapshot.SensorWarningRules[0].SensorID);

                CollectionAssert.AreEqual(new[] { "warning" }, snapshots[0].Snapshot.ActiveSensorWarningRuleIDs.ToArray());

                Assert.AreSame(snapshots[1].Snapshot, session.Current);
                Assert.AreSame(HardwareMonitorSnapshot.Empty, session.Current.Hardware);

                Assert.AreEqual(string.Empty, session.Current.ErrorMessage);

                Assert.AreEqual(string.Empty   , ConnectionSession.SanitizeError(null)               );
                Assert.AreEqual("first  second", ConnectionSession.SanitizeError(" first\r\nsecond "));

                Assert.HasCount(240, ConnectionSession.SanitizeError(new string('x', 300)));

                // Act
                session.Start();
                session.Start();

                await client.DiscoveryStarted.WaitAsync(TimeSpan.FromSeconds(10));

                // Assert
                var connectionOptions   = clientFactory.ConnectionOptions;
                var subscriptionOptions = clientFactory.SubscriptionOptions;

                Assert.AreEqual(1, clientFactory.CreateCount);
                Assert.AreEqual("example.test", connectionOptions.Host);
                Assert.AreEqual(12345, connectionOptions.Port);
                Assert.AreEqual("token", connectionOptions.AuthenticationToken);

                Assert.IsTrue(connectionOptions.UseTLS);
                Assert.IsTrue(connectionOptions.AllowUntrustedServerCertificate);
                Assert.IsFalse(connectionOptions.UseLocalTransport);

                Assert.AreEqual(HardwareMonitorUpdateMode.Delta, subscriptionOptions.UpdateMode);
                Assert.AreEqual(StreamDeckPluginConstants.ServiceUpdateInterval, subscriptionOptions.UpdateInterval);
                Assert.AreEqual(TimeSpan.FromSeconds(5), subscriptionOptions.RediscoveryInterval);

                session.Dispose();
                session.Dispose();

                await client.Disposed.WaitAsync(TimeSpan.FromSeconds(10));

                var disposed = new ConnectionSession(profile, logger, clientFactory);

                disposed.Dispose();

                Assert.ThrowsExactly<ObjectDisposedException>(() => disposed.Start());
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
