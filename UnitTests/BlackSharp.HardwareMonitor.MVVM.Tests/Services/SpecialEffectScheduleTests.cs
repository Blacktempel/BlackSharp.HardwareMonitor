// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Services;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.Services
{
    /// <summary>
    /// Verifies automatic and manually selected seasonal interface decorations.
    /// </summary>
    [TestClass]
    public sealed class SpecialEffectScheduleTests
    {
        #region Public

        /// <summary>
        /// Verifies the defined seasonal display windows.
        /// </summary>
        [TestMethod]
        public void AutomaticSelectionFollowsEnabledEventWindows()
        {
            // Arrange
            var settings = new HardwareMonitorSettings();

            // Act
            var halloween              = SpecialEffectSchedule.Resolve(new DateTime(2026, 10, 31), settings);
            var halloweenAfter         = SpecialEffectSchedule.Resolve(new DateTime(2026, 11,  1), settings);
            var easter                 = SpecialEffectSchedule.Resolve(new DateTime(2027,  3, 28), settings);
            var valentinesDay          = SpecialEffectSchedule.Resolve(new DateTime(2027,  2, 14), settings);
            var dayBeforeValentinesDay = SpecialEffectSchedule.Resolve(new DateTime(2027,  2, 13), settings);
            var ordinary               = SpecialEffectSchedule.Resolve(new DateTime(2026,  8,  1), settings);
            var firstAdvent            = SpecialEffectSchedule.Resolve(new DateTime(2026, 11, 29), settings);
            var beforeAdvent           = SpecialEffectSchedule.Resolve(new DateTime(2026, 11, 28), settings);

            // Assert
            Assert.AreEqual(SpecialEffectKind.Halloween    , halloween             );
            Assert.AreEqual(SpecialEffectKind.Halloween    , halloweenAfter        );
            Assert.AreEqual(SpecialEffectKind.Easter       , easter                );
            Assert.AreEqual(SpecialEffectKind.ValentinesDay, valentinesDay         );
            Assert.AreEqual(SpecialEffectKind.Automatic    , dayBeforeValentinesDay);
            Assert.AreEqual(SpecialEffectKind.Automatic    , ordinary              );
            Assert.AreEqual(SpecialEffectKind.Christmas    , firstAdvent           );
            Assert.AreEqual(SpecialEffectKind.Automatic    , beforeAdvent          );
        }

        /// <summary>
        /// Verifies that manual selection overrides the calendar.
        /// </summary>
        [TestMethod]
        public void PermanentSelectionRespectsGlobalSwitch()
        {
            // Arrange
            var settings = new HardwareMonitorSettings
            {
                ForcedSpecialEffect   = SpecialEffectKind.Halloween,
                EnabledSpecialEffects = new List<SpecialEffectKind>(),
            };

            // Act
            var forced = SpecialEffectSchedule.Resolve(new DateTime(2026, 8, 1), settings);
            settings.SpecialEffectsEnabled = false;

            var disabled = SpecialEffectSchedule.Resolve(new DateTime(2026, 10, 31), settings);

            // Assert
            Assert.AreEqual(SpecialEffectKind.Halloween, forced);
            Assert.AreEqual(SpecialEffectKind.Automatic, disabled);
        }

        #endregion
    }
}
