// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Security.Windows;
using BlackSharp.HardwareMonitor.StreamDeck.Connections;
using BlackSharp.HardwareMonitor.StreamDeck.Logging;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using System.Collections.Concurrent;

namespace BlackSharp.HardwareMonitor.StreamDeck.Tests.Connections
{
    /// <summary>
    /// Verifies profile ownership and shared session management.
    /// </summary>
    [TestClass]
    public sealed class ConnectionManagerTests
    {
        #region Public

        /// <summary>
        /// Verifies profile validation, persistence, session reuse, event forwarding, and disposal.
        /// </summary>
        [TestMethod]
        public async Task ManagerMaintainsProfilesAndSharedSessions()
        {
            // Arrange
            var directory     = Path.Combine(Path.GetTempPath(), "BlackSharp-StreamDeck-" + Guid.NewGuid().ToString("N"));
            var clientFactory = new TestConnectionClientFactory();

            // Act and assert
            try
            {
                using var logger = new PluginLogger(Path.Combine(directory, "plugin.log"));

                using var manager = new ConnectionManager(
                    new PluginConfigurationStore(Path.Combine(directory, "profiles.json")),
                    logger,
                    clientFactory);

                Assert.AreEqual("auto", manager.Language);

                Assert.HasCount(1, manager.GetProfiles());

                Assert.AreSame(ConnectionSnapshot.Empty, manager.GetCurrent("missing"));

                Assert.IsNull(manager.GetSession("missing"));

                var detached = manager.GetProfiles()[0];

                detached.Name = "Changed outside manager";

                Assert.AreNotEqual(detached.Name, manager.GetProfiles()[0].Name);

                Assert.ThrowsExactly<ArgumentNullException>(() => manager.SaveRemoteProfile(null, string.Empty));
                Assert.ThrowsExactly<InvalidOperationException>(
                    () => manager.SaveRemoteProfile(new ConnectionProfile { IsLocal = true }, string.Empty));
                Assert.ThrowsExactly<ArgumentException>(
                    () => manager.SaveRemoteProfile(new ConnectionProfile { Host = " ", Port = 1234 }, string.Empty));
                Assert.ThrowsExactly<ArgumentException>(
                    () => manager.SaveRemoteProfile(new ConnectionProfile { Host = "host", Port = 0 }, string.Empty));

                var profile = new ConnectionProfile
                {
                    ID                              = "ignored-for-new-profile",
                    Name                            = " ",
                    Host                            = "  example.test  ",
                    Port                            = 12345,
                    UseTLS                          = true,
                    AllowUntrustedServerCertificate = true,
                };

                var profileID = manager.SaveRemoteProfile(profile, "  token  ");
                var saved     = manager.GetProfiles().Single(item => item.ID == profileID);

                Assert.AreEqual(profileID     , profile.ID);
                Assert.AreEqual("example.test", saved.Name);
                Assert.AreEqual("example.test", saved.Host);

                Assert.IsFalse(string.IsNullOrWhiteSpace(saved.ProtectedAuthenticationToken));

                Assert.AreEqual("token", WindowsDataProtector.Unprotect(saved.ProtectedAuthenticationToken));

                var remoteSession = manager.GetSession(profileID);

                Assert.IsNotNull(remoteSession);

                await clientFactory.RemoteClient.DiscoveryStarted.WaitAsync(TimeSpan.FromSeconds(10));

                Assert.AreSame(remoteSession, manager.GetSession(profileID));

                profile.Name = " Updated ";
                profile.Host = " updated.test ";

                manager.SaveRemoteProfile(profile, string.Empty);

                await clientFactory.RemoteClient.Disposed.WaitAsync(TimeSpan.FromSeconds(10));

                saved = manager.GetProfiles().Single(item => item.ID == profileID);

                Assert.AreEqual("Updated"     , saved.Name);
                Assert.AreEqual("updated.test", saved.Host);

                Assert.IsFalse(string.IsNullOrWhiteSpace(saved.ProtectedAuthenticationToken));

                Assert.AreSame(ConnectionSnapshot.Empty, manager.GetCurrent(profileID));

                manager.SetLanguage("  fr-FR  ");

                Assert.AreEqual("fr-FR", manager.Language);

                manager.SetLanguage(" ");

                Assert.AreEqual("auto", manager.Language);

                Assert.IsFalse(manager.DeleteRemoteProfile("missing"));
                Assert.IsFalse(manager.DeleteRemoteProfile(StreamDeckPluginConstants.LocalProfileID));

                Assert.IsTrue(manager.DeleteRemoteProfile(profileID));

                var forwarded = new ConcurrentQueue<ConnectionSnapshotEventArgs>();

                manager.SnapshotChanged += (_, eventArgs) => forwarded.Enqueue(eventArgs);

                var localSession = manager.GetSession(StreamDeckPluginConstants.LocalProfileID);

                await clientFactory.LocalClient.DiscoveryStarted.WaitAsync(TimeSpan.FromSeconds(10));

                localSession.Publish(
                    ConnectionState.Connected,
                    new HardwareMonitorSnapshot { SnapshotRevision = 42 },
                    string.Empty);

                var published = forwarded.SingleOrDefault(item =>
                    item.ProfileID == StreamDeckPluginConstants.LocalProfileID
                 && item.Snapshot.Hardware.SnapshotRevision == 42);

                Assert.IsNotNull(published);

                Assert.AreEqual(42, published.Snapshot.Hardware.SnapshotRevision);

                Assert.AreNotSame(ConnectionSnapshot.Empty, manager.GetCurrent(StreamDeckPluginConstants.LocalProfileID));

                manager.Dispose();
                manager.Dispose();

                await clientFactory.LocalClient.Disposed.WaitAsync(TimeSpan.FromSeconds(10));

                Assert.ThrowsExactly<ObjectDisposedException>(
                    () => manager.GetSession(StreamDeckPluginConstants.LocalProfileID));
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
