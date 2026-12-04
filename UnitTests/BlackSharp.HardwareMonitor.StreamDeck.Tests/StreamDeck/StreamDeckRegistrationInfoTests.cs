// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.StreamDeck;

namespace BlackSharp.HardwareMonitor.StreamDeck.Tests.StreamDeck
{
    /// <summary>
    /// Verifies registration metadata parsing and defaults.
    /// </summary>
    [TestClass]
    public sealed class StreamDeckRegistrationInfoTests
    {
        #region Public

        /// <summary>
        /// Verifies device metadata and null application strings are normalized.
        /// </summary>
        [TestMethod]
        public void Parse_ReturnsRegisteredDevicesAndSafeStringDefaults()
        {
            // Act and assert
            var result = StreamDeckRegistrationInfo.Parse(
                "{\"application\":{\"language\":null,\"version\":null},"
              + "\"devices\":[{\"id\":\"device\",\"name\":\"Deck\",\"type\":7,"
              + "\"size\":{\"columns\":4,\"rows\":2}}]}");

            Assert.AreEqual("en"        , result.Language          );
            Assert.AreEqual(string.Empty, result.ApplicationVersion);

            Assert.HasCount(1, result.Devices);

            Assert.AreEqual("device", result.Devices[0].ID     );
            Assert.AreEqual("Deck"  , result.Devices[0].Name   );
            Assert.AreEqual(7       , result.Devices[0].Type   );
            Assert.AreEqual(4       , result.Devices[0].Columns);
            Assert.AreEqual(2       , result.Devices[0].Rows   );

            var withoutDevices = StreamDeckRegistrationInfo.Parse(
                "{\"application\":{\"language\":\"en\",\"version\":\"1\"}}");

            Assert.HasCount(0, withoutDevices.Devices);
        }

        #endregion
    }
}
