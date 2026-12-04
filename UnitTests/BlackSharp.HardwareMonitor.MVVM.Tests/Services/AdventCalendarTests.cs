// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.Services
{
    /// <summary>
    /// Verifies the date-dependent Advent wreath candle count.
    /// </summary>
    [TestClass]
    public sealed class AdventCalendarTests
    {
        #region Public

        /// <summary>
        /// Verifies the four Sundays and the dates directly around the 2026 Advent season.
        /// </summary>
        [TestMethod]
        public void CandleCountAdvancesOnEachAdventSunday()
        {
            // Arrange
            var dates = new[]
            {
                new DateTime(2026, 11, 28),
                new DateTime(2026, 11, 29),
                new DateTime(2026, 12,  5),
                new DateTime(2026, 12,  6),
                new DateTime(2026, 12, 13),
                new DateTime(2026, 12, 20),
                new DateTime(2026, 12, 25),
                new DateTime(2027,  1,  1),
            };

            // Act
            var counts = dates.Select(AdventCalendar.GetLitCandleCount).ToArray();

            // Assert
            CollectionAssert.AreEqual(new[] { 0, 1, 1, 2, 3, 4, 4, 0 }, counts);

            Assert.AreEqual(new DateTime(2026, 11, 29), AdventCalendar.GetFirstAdventSunday(2026));
        }

        /// <summary>
        /// Verifies a year whose first Advent Sunday lies in early December.
        /// </summary>
        [TestMethod]
        public void FirstAdventCanFallInDecember()
        {
            // Arrange
            var firstAdvent = new DateTime(2024, 12, 1);

            // Act
            var resolved   = AdventCalendar.GetFirstAdventSunday(2024);
            var firstCount = AdventCalendar.GetLitCandleCount(firstAdvent);

            // Assert
            Assert.AreEqual(firstAdvent, resolved);
            Assert.AreEqual(1, firstCount);
        }

        #endregion
    }
}
