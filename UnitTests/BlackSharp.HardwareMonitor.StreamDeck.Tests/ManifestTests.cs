// SPDX-License-Identifier: MPL-2.0

using System.Text.Json;

namespace BlackSharp.HardwareMonitor.StreamDeck.Tests
{
    /// <summary>
    /// Verifies stable marketplace and action metadata in the distributed manifest.
    /// </summary>
    [TestClass]
    public sealed class ManifestTests
    {
        #region Public

        /// <summary>
        /// Verifies SDK 3, Stream Deck 6.9, Windows and generic key/encoder action declarations.
        /// </summary>
        [TestMethod]
        public void Manifest_DistributedMetadata_DeclaresRequiredCompatibility()
        {
            // Arrange
            var path = Path.Combine(AppContext.BaseDirectory, "manifest.json");

            using var document = JsonDocument.Parse(File.ReadAllText(path));

            var root = document.RootElement;

            // Act
            var action = root.GetProperty("Actions")[0];
            var controllers = action.GetProperty("Controllers")
                .EnumerateArray()
                .Select(value => value.GetString())
                .ToArray();

            // Assert
            Assert.AreEqual("com.blacksharp.hardwaremonitor"       , root.GetProperty("UUID").GetString()                                  );
            Assert.AreEqual(3                                      , root.GetProperty("SDKVersion").GetInt32()                             );
            Assert.AreEqual("6.9"                                  , root.GetProperty("Software").GetProperty("MinimumVersion").GetString());
            Assert.AreEqual("com.blacksharp.hardwaremonitor.sensor", action.GetProperty("UUID").GetString()                                );

            CollectionAssert.AreEquivalent(new[] { "Keypad", "Encoder" }, controllers);
        }

        #endregion
    }
}
