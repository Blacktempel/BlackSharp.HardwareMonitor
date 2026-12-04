// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.Services
{
    /// <summary>
    /// Verifies direct and typo-tolerant hardware search matching.
    /// </summary>
    [TestClass]
    public sealed class HardwareSearchMatcherTests
    {
        #region Public

        /// <summary>
        /// Verifies that accents and case do not prevent direct matches.
        /// </summary>
        [TestMethod]
        public void NormalizeMatchesAccentedNames()
        {
            // Arrange
            var query = HardwareSearchMatcher.Normalize("TEMPERATURE");

            // Act
            var rank = HardwareSearchMatcher.Match(query, "Température", string.Empty, "Température");

            // Assert
            Assert.AreEqual(0, rank);
        }

        /// <summary>
        /// Verifies that an adjacent character swap matches a longer sensor name.
        /// </summary>
        [TestMethod]
        public void MatchAcceptsAdjacentSwapInSubstring()
        {
            // Arrange
            var query = HardwareSearchMatcher.Normalize("memroy");

            // Act
            var rank = HardwareSearchMatcher.Match(query, "System Memory Load", string.Empty, "System Memory Load");

            // Assert
            Assert.AreEqual(3, rank);
        }

        /// <summary>
        /// Verifies that short unrelated queries do not produce fuzzy matches.
        /// </summary>
        [TestMethod]
        public void MatchRejectsUnrelatedShortQuery()
        {
            // Arrange
            var query = HardwareSearchMatcher.Normalize("gpu");

            // Act
            var rank = HardwareSearchMatcher.Match(query, "Memory", "RAM", "System Memory");

            // Assert
            Assert.IsNull(rank);
        }

        /// <summary>
        /// Verifies that a multiword query can include the hardware name and a child name.
        /// </summary>
        [TestMethod]
        public void MatchFindsHardwareAndChildPhrase()
        {
            // Arrange
            var query = HardwareSearchMatcher.Normalize("memory load");

            // Act
            var rank = HardwareSearchMatcher.Match(query, "Load", string.Empty, "System Memory Load");

            // Assert
            Assert.AreEqual(2, rank);
        }

        /// <summary>
        /// Verifies that plain-text queries match labels containing punctuation.
        /// </summary>
        [TestMethod]
        public void MatchIgnoresSymbolsInSensorName()
        {
            // Arrange
            var query = HardwareSearchMatcher.Normalize("cpu tctl");

            // Act
            var rank = HardwareSearchMatcher.Match(query, "CPU (Tctl)", string.Empty, "CPU (Tctl)");

            // Assert
            Assert.AreEqual(1, rank);
        }

        #endregion
    }
}
