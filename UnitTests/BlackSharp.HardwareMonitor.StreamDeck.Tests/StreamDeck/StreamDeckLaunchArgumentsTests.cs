// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.StreamDeck;

namespace BlackSharp.HardwareMonitor.StreamDeck.Tests.StreamDeck
{
    /// <summary>
    /// Verifies native plugin launch-argument validation.
    /// </summary>
    [TestClass]
    public sealed class StreamDeckLaunchArgumentsTests
    {
        #region Public

        /// <summary>
        /// Verifies that a complete Stream Deck registration payload is parsed.
        /// </summary>
        [TestMethod]
        public void Parse_ValidRegistration_ReturnsArguments()
        {
            // Arrange
            var args = new[]
            {
                "-port", "12345",
                "-pluginUUID", "com.blacksharp.hardwaremonitor",
                "-registerEvent", "registerPlugin",
                "-info", "{\"application\":{\"language\":\"de\",\"version\":\"7.1.0\"},\"devices\":[]}",
            };

            // Act
            var result = StreamDeckLaunchArguments.Parse(args);

            // Assert
            Assert.AreEqual(12345                           , result.Port                               );
            Assert.AreEqual("com.blacksharp.hardwaremonitor", result.PluginUUID                         );
            Assert.AreEqual("de"                            , result.RegistrationInfo.Language          );
            Assert.AreEqual("7.1.0"                         , result.RegistrationInfo.ApplicationVersion);
        }

        /// <summary>
        /// Verifies that the registration identifier supplied by Stream Deck is retained verbatim.
        /// </summary>
        [TestMethod]
        public void Parse_StreamDeckRegistrationIdentifier_ReturnsIdentifier()
        {
            // Arrange
            var args = new[]
            {
                "-port", "12345",
                "-pluginUUID", "com.example.other",
                "-registerEvent", "registerPlugin",
                "-info", "{\"application\":{\"language\":\"en\",\"version\":\"7.1.0\"}}",
            };

            // Act
            var result = StreamDeckLaunchArguments.Parse(args);

            // Assert
            Assert.AreEqual("com.example.other", result.PluginUUID);
        }

        #endregion
    }
}
