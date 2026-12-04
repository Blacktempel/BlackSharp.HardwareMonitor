// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.Connections;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.StreamDeck.Tests.Connections
{
    /// <summary>
    /// Verifies detached connection profile and snapshot data objects.
    /// </summary>
    [TestClass]
    public sealed class ConnectionModelTests
    {
        #region Public

        /// <summary>
        /// Verifies that active service warning rules match the selected sensor identifiers.
        /// </summary>
        [TestMethod]
        public void ConnectionSnapshotMatchesActiveServiceWarnings()
        {
            // Arrange
            var snapshot = new ConnectionSnapshot
            {
                State              = ConnectionState.Connected,
                SensorWarningRules =
                [
                    new SensorWarningRule
                    {
                        ID         = "rule",
                        HardwareID = "hardware",
                        SensorID   = "sensor",
                        IsEnabled  = true,
                    },
                ],
                ActiveSensorWarningRuleIDs = ["RULE"],
            };

            // Act
            var matching    = snapshot.IsSensorWarningActive("HARDWARE", "SENSOR");
            var otherSensor = snapshot.IsSensorWarningActive("hardware", "other" );

            snapshot.SensorWarningRules[0].IsEnabled = false;

            var disabled = snapshot.IsSensorWarningActive("hardware", "sensor");

            // Assert
            Assert.IsTrue(matching);
            Assert.IsFalse(otherSensor);
            Assert.IsFalse(disabled);
            Assert.IsFalse(ConnectionSnapshot.Empty.IsSensorWarningActive("hardware", "sensor"));
        }

        /// <summary>
        /// Verifies profile cloning, configuration defaults, snapshots, and event arguments.
        /// </summary>
        [TestMethod]
        public void ModelsRetainAllConnectionValues()
        {
            // Act and assert
            var profile = new ConnectionProfile
            {
                ID                              = "id",
                Name                            = "name",
                Host                            = "host",
                Port                            = 1234,
                UseTLS                          = true,
                AllowUntrustedServerCertificate = true,
                ProtectedAuthenticationToken    = "protected",
                IsLocal                         = true,
            };
            var clone = profile.Clone();

            Assert.AreNotSame(profile, clone);

            Assert.AreEqual(profile.ID                             , clone.ID                             );
            Assert.AreEqual(profile.Name                           , clone.Name                           );
            Assert.AreEqual(profile.Host                           , clone.Host                           );
            Assert.AreEqual(profile.Port                           , clone.Port                           );
            Assert.AreEqual(profile.UseTLS                         , clone.UseTLS                         );
            Assert.AreEqual(profile.AllowUntrustedServerCertificate, clone.AllowUntrustedServerCertificate);
            Assert.AreEqual(profile.ProtectedAuthenticationToken   , clone.ProtectedAuthenticationToken   );
            Assert.AreEqual(profile.IsLocal                        , clone.IsLocal                        );

            var configuration = new PluginConfiguration();

            Assert.AreEqual(StreamDeckPluginConstants.ConfigurationVersion, configuration.Version );
            Assert.AreEqual("auto"                                        , configuration.Language);

            Assert.HasCount(0, configuration.Profiles);

            var timestamp = DateTime.UtcNow;
            var snapshot = new ConnectionSnapshot
            {
                State        = ConnectionState.Error,
                Hardware     = new HardwareMonitorSnapshot { SnapshotRevision = 5 },
                ErrorMessage = "error",
                TimestampUtc = timestamp,
            };
            var eventArgs = new ConnectionSnapshotEventArgs("id", snapshot);

            Assert.AreEqual(ConnectionState.Error, snapshot.State                    );
            Assert.AreEqual(5                    , snapshot.Hardware.SnapshotRevision);
            Assert.AreEqual("error"              , snapshot.ErrorMessage             );
            Assert.AreEqual(timestamp            , snapshot.TimestampUtc             );
            Assert.AreEqual("id"                 , eventArgs.ProfileID               );

            Assert.AreSame(snapshot, eventArgs.Snapshot);
            Assert.AreSame(HardwareMonitorSnapshot.Empty, ConnectionSnapshot.Empty.Hardware);
        }

        #endregion
    }
}
