// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.UI.Services;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitor.UI.Tests.Services
{
    /// <summary>
    /// Verifies encoding of diagnostic data in an unknown SMBus issue draft.
    /// </summary>
    [TestClass]
    public sealed class UnknownSMBusIssueTests
    {
        #region Public

        /// <summary>
        /// Verifies that controller records and special characters stay inside the issue body.
        /// </summary>
        [TestMethod]
        public void IssueDraftEncodesPCIRecordsAndOptionalDiagnostics()
        {
            // Arrange
            var args = new UnknownSMBusCandidatesEventArgs(
                [
                    new SMBusCandidateModel { PCIAddress = 0x00001F03, VendorID = 0x8086, DeviceID = 0xFFFF },
                    new SMBusCandidateModel { PCIAddress = 0x04561F03, VendorID = 0x1022, DeviceID = 0x7563 },
                ],
                "CPU A & B?",
                null,
                "1.2.3+commit",
                "fixture-hash");

            // Act
            var uri        = AvaloniaUnknownSMBusDialogService.CreateIssueUri(args);
            var parameters = uri.Query.TrimStart('?').Split('&');

            // Assert
            Assert.AreEqual("https", uri.Scheme);
            Assert.AreEqual("github.com", uri.Host);
            Assert.EndsWith("/BlackSharp.Driver/issues/new", uri.AbsolutePath);
            Assert.HasCount(2, parameters);
            Assert.AreEqual("title=Unknown SMBus controller(s)", Uri.UnescapeDataString(parameters[0]));

            var body = Uri.UnescapeDataString(parameters[1]);

            Assert.Contains("SMBus Controller: VendorID: 0x8086 | DeviceID: 0xFFFF | PCIAddress: 0x00001F03", body);
            Assert.Contains("SMBus Controller: VendorID: 0x1022 | DeviceID: 0x7563 | PCIAddress: 0x04561F03", body);
            Assert.Contains("- CPU A & B?", body);
            Assert.Contains("Operating system info:" + Environment.NewLine + "- not available", body);
            Assert.Contains("- Version: 1.2.3+commit", body);
            Assert.Contains("- Hash: fixture-hash", body);
        }

        #endregion
    }
}
