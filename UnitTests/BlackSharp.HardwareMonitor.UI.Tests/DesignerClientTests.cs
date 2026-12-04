// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.UI.MockData;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies the simulated service mutations exercised by MOSAIC designer previews.
    /// </summary>
    [TestClass]
    public sealed class DesignerClientTests
    {
        #region Public

        /// <summary>
        /// Verifies that the designer stores its own copy of the applied settings drafts.
        /// </summary>
        [TestMethod]
        public async Task DesignerServiceKeepsIndependentConfigurationAndCredentialDrafts()
        {
            // Arrange
            var token = CancellationToken.None;
            using var client = new MockHardwareMonitorClient(null, "Preview", "Sample OS", HardwareMonitorAccessRole.Administrator);

            var connection = new HardwareMonitorConnectionOptions { Host = "preview.local", Port = 4821, UseTLS = true };
            var hardware   = new HardwareMonitorHardwareOptions { IncludeStorage = false };
            var intervals  = new HardwareCategoryUpdateIntervals { CPU = TimeSpan.FromSeconds(5) };
            var credential = new HardwareMonitorCredentialUpdate
            {
                ID      = "preview-user",
                Name    = "Preview user",
                Role    = HardwareMonitorAccessRole.User,
                Enabled = false,
            };

            // Act
            client.ApplyConnectionOptions(connection);
            await client.UpdateHardwareMonitoringAsync(new HardwareMonitorSubscriptionOptions
            {
                IncludeHiddenSensors = true,
                HardwareOptions      = hardware,
                RediscoveryInterval  = TimeSpan.FromSeconds(12),
                UpdateInterval       = TimeSpan.FromSeconds(2),
            }, token);
            await client.UpdateServiceConfigurationAndCredentialsAsync(new HardwareMonitorServiceConfiguration
            {
                HardwareCategoryUpdateIntervals = intervals,
                ServiceUpdateInterval           = TimeSpan.FromSeconds(3),
            }, [credential], token);

            connection.Port         = 4921;
            credential.Name         = "Unsaved edit";
            intervals.CPU           = TimeSpan.FromSeconds(30);
            hardware.IncludeStorage = true;

            var saved = await client.GetServiceConfigurationAsync(token);

            // Assert
            Assert.AreEqual(4821, saved.Configuration.Port);
            Assert.IsTrue(saved.Configuration.UseTLS);
            Assert.IsTrue(saved.Configuration.IncludeHiddenSensors);
            Assert.IsFalse(saved.Configuration.HardwareOptions.IncludeStorage);
            Assert.AreEqual(TimeSpan.FromSeconds(2), client.UpdateInterval);
            Assert.AreEqual(TimeSpan.FromSeconds(3), saved.Configuration.ServiceUpdateInterval);
            Assert.AreEqual(TimeSpan.FromSeconds(5), saved.Configuration.HardwareCategoryUpdateIntervals.CPU);
            Assert.AreEqual(TimeSpan.FromSeconds(12), saved.Configuration.RediscoveryInterval);
            Assert.AreEqual("preview-user", saved.Credentials.Single().ID);
            Assert.AreEqual("Preview user", saved.Credentials.Single().Name);
            Assert.IsFalse(saved.Credentials.Single().Enabled);

            // Act
            saved.Configuration.HardwareOptions.IncludeStorage         = true;
            saved.Configuration.HardwareCategoryUpdateIntervals.CPU    = TimeSpan.FromSeconds(20);
            await client.SetServiceUpdateIntervalAsync(TimeSpan.FromSeconds(4), token);
            await client.SetHardwareCategoryUpdateIntervalsAsync(null, token);
            var defaults = await client.GetServiceConfigurationAsync(token);

            // Assert
            Assert.AreEqual(TimeSpan.FromSeconds(4), defaults.Configuration.ServiceUpdateInterval);
            Assert.IsNull(defaults.Configuration.HardwareCategoryUpdateIntervals.CPU);
            Assert.IsFalse(defaults.Configuration.HardwareOptions.IncludeStorage);
        }

        /// <summary>
        /// Checks that the designer can create, edit, or remove a draft warning rule without changing the sample rules.
        /// </summary>
        [TestMethod]
        public async Task DesignerWarningRulesSupportAnIsolatedEditAndRemoveCycle()
        {
            // Arrange
            var token = CancellationToken.None;
            using var client = new MockHardwareMonitorClient(null, "Preview", "Sample OS",
                HardwareMonitorAccessRole.Administrator, includeDesignerPresentation: true);

            var sampleRules = await client.GetSensorWarningRulesAsync(token);
            var draft = new SensorWarningRule
            {
                ID         = "Draft",
                HardwareID = sampleRules[0].HardwareID,
                SensorID   = sampleRules[0].SensorID,
                Threshold  = 80,
                Comparison = SensorWarningComparison.Above,
            };

            // Act
            await client.UpsertSensorWarningRuleAsync(draft, token);
            draft.Threshold = 45;
            var firstEdit = await client.GetSensorWarningRulesAsync(token);

            // Assert
            Assert.HasCount(sampleRules.Count + 1, firstEdit);
            Assert.AreEqual(80D, firstEdit.Single(rule => rule.ID == "Draft").Threshold);

            // Act
            draft.ID = "DRAFT";
            await client.UpsertSensorWarningRuleAsync(draft, token);
            var secondEdit = await client.GetSensorWarningRulesAsync(token);
            await client.RemoveSensorWarningRuleAsync("draft", token);
            var remaining = await client.GetSensorWarningRulesAsync(token);

            // Assert
            Assert.HasCount(firstEdit.Count, secondEdit);
            Assert.AreEqual(45D, secondEdit.Single(rule => rule.ID == "DRAFT").Threshold);
            CollectionAssert.AreEqual(sampleRules.Select(rule => rule.ID).ToArray(), remaining.Select(rule => rule.ID).ToArray());
        }

        #endregion
    }
}
