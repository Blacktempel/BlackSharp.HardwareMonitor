// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.Connections;

namespace BlackSharp.HardwareMonitor.StreamDeck.Tests.Connections
{
    /// <summary>
    /// Verifies isolated persistence and normalization of Stream Deck plugin profiles.
    /// </summary>
    [TestClass]
    public sealed class PluginConfigurationStoreTests
    {
        #region Public

        /// <summary>
        /// Verifies missing, malformed, locked, saved, and normalized configuration files.
        /// </summary>
        [TestMethod]
        public void Load_AndSaveNormalizeConfigurationWithoutUsingTheUserProfile()
        {
            // Arrange
            var directory = CreateTemporaryDirectory();
            var path      = Path.Combine(directory, "profiles.json");

            // Act and assert
            try
            {
                var store   = new PluginConfigurationStore(path);
                var initial = store.Load();

                Assert.AreEqual(StreamDeckPluginConstants.ConfigurationVersion, initial.Version );
                Assert.AreEqual("auto"                                        , initial.Language);

                Assert.HasCount(1, initial.Profiles);

                Assert.IsTrue(initial.Profiles[0].IsLocal);

                initial.Version  = int.MaxValue;
                initial.Language = "  de-DE  ";
                initial.Profiles.Add(null);
                initial.Profiles.Add(new ConnectionProfile { ID = " ", Port = 1234 });
                initial.Profiles.Add(new ConnectionProfile { ID = "invalid-port", Port = 0 });
                initial.Profiles.Add(
                    new ConnectionProfile
                    {
                        ID   = "  remote  ",
                        Name = " ",
                        Host = " ",
                        Port = 1234,
                    });

                var local = initial.Profiles[0];

                local.ID                              = "changed";
                local.Name                            = "changed";
                local.Host                            = "changed";
                local.Port                            = 1;
                local.UseTLS                          = true;
                local.AllowUntrustedServerCertificate = true;
                local.ProtectedAuthenticationToken    = "secret";

                store.Save(initial);

                var saved       = store.Load();
                var savedLocal  = saved.Profiles.Single(profile => profile.IsLocal);
                var savedRemote = saved.Profiles.Single(profile => !profile.IsLocal);

                Assert.AreEqual(StreamDeckPluginConstants.ConfigurationVersion, saved.Version  );
                Assert.AreEqual("de-DE"                                       , saved.Language );
                Assert.AreEqual(StreamDeckPluginConstants.LocalProfileID      , savedLocal.ID  );
                Assert.AreEqual("Local"                                       , savedLocal.Name);
                Assert.AreEqual("127.0.0.1"                                   , savedLocal.Host);
                Assert.AreEqual(48731                                         , savedLocal.Port);

                Assert.IsFalse(savedLocal.UseTLS);
                Assert.IsFalse(savedLocal.AllowUntrustedServerCertificate);

                Assert.AreEqual(string.Empty, savedLocal.ProtectedAuthenticationToken);
                Assert.AreEqual("remote"    , savedRemote.ID                         );
                Assert.AreEqual("127.0.0.1" , savedRemote.Name                       );
                Assert.AreEqual("127.0.0.1" , savedRemote.Host                       );

                File.WriteAllText(path, "not json");

                Assert.HasCount(1, store.Load().Profiles);

                File.WriteAllText(path, "{}");

                using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    Assert.HasCount(1, store.Load().Profiles);
                }

                Assert.ThrowsExactly<ArgumentNullException>(() => store.Save(null));
                Assert.ThrowsExactly<ArgumentException>(() => new PluginConfigurationStore(null));
                Assert.ThrowsExactly<ArgumentException>(() => new PluginConfigurationStore(" "));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates an isolated temporary directory for one test.
        /// </summary>
        /// <returns>The created directory.</returns>
        private static string CreateTemporaryDirectory()
        {
            var path = Path.Combine(Path.GetTempPath(), "BlackSharp-StreamDeck-" + Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(path);

            return path;
        }

        #endregion
    }
}
