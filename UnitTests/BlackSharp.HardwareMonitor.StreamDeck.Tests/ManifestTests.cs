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
        /// Verifies the SDK version, minimum Stream Deck version, category, identifiers and controller types.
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
            Assert.AreEqual("7.1"                                  , root.GetProperty("Software").GetProperty("MinimumVersion").GetString());
            Assert.AreEqual(root.GetProperty("Name").GetString()   , root.GetProperty("Category").GetString()                              );
            Assert.AreEqual("com.blacksharp.hardwaremonitor.sensor", action.GetProperty("UUID").GetString()                                );

            CollectionAssert.AreEquivalent(new[] { "Keypad", "Encoder" }, controllers);
        }

        #endregion
    }
}
