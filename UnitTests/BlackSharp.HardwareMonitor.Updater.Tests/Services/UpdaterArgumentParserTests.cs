// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Updater.Services;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.CommandLine;

namespace BlackSharp.HardwareMonitor.Updater.Tests.Services
{
    /// <summary>
    /// Verifies the updater arguments passed by local and remote launchers.
    /// </summary>
    [TestClass]
    public sealed class UpdaterArgumentParserTests
    {
        #region Public

        /// <summary>
        /// Verifies that the remote job retains its identity, status files and trusted signature options.
        /// </summary>
        [TestMethod]
        public void RemoteModeTakesPrecedenceAndKeepsJobAndSignatureSettings()
        {
            // Arrange
            var args = new[]
            {
                UpdateCommandLine.StartUpdateArg,
                UpdateCommandLine.StartSelfUpdateArg,
                UpdateCommandLine.StartRemoteUpdateArg.ToUpperInvariant(),
                UpdateCommandLine.CallingApplicationArg + "=\"MOSAIC Test/MOSAIC\"",
                UpdateCommandLine.CallingProcessIDArg + "=725",
                UpdateCommandLine.RemoteUpdateJobIDArg + "=job-1",
                UpdateCommandLine.RemoteUpdateStatusPathArg + "=job/status.json",
                UpdateCommandLine.RemoteUpdateCancellationPathArg + "=job/cancel",
                UpdateCommandLine.VerifySignaturesArg + "=yes",
                UpdateCommandLine.TrustedPublisherArg + "=Publisher",
                UpdateCommandLine.TrustedThumbprintArg + "= A1; B2, , C3",
                UpdateCommandLine.SkipUserOptOutArg,
                UpdateCommandLine.RepairArg,
            };

            // Act
            var options = UpdaterArgumentParser.Parse(args);

            // Assert
            Assert.AreEqual(UpdaterLaunchMode.StartRemoteUpdate, options.Mode);
            Assert.AreEqual("MOSAIC Test/MOSAIC", options.CallingApplicationPath);
            Assert.AreEqual(725, options.CallingProcessID);
            Assert.AreEqual("job-1", options.RemoteUpdateJobID);
            Assert.AreEqual("job/status.json", options.RemoteUpdateStatusPath);
            Assert.AreEqual("job/cancel", options.RemoteUpdateCancellationPath);
            Assert.IsTrue(options.SignatureVerification.Enabled);
            Assert.AreEqual("Publisher", options.SignatureVerification.TrustedPublisherSubject);
            CollectionAssert.AreEqual(new[] { "A1", "B2", "C3" }, options.SignatureVerification.TrustedThumbprints.ToArray());
            Assert.IsTrue(options.SkipUserOptOut);
            Assert.IsTrue(options.Repair);
        }

        /// <summary>
        /// Verifies that the opt-out timer is limited and an explicit signature option overrides the flag.
        /// </summary>
        /// <param name="timeout">The timeout provided by the launcher.</param>
        /// <param name="expectedTimeout">The expected effective timeout.</param>
        [TestMethod]
        [DataRow("1", 5)]
        [DataRow("900", 300)]
        [DataRow("invalid", 30)]
        public void SelfUpdateValidatesTimeoutAndHonorsAnExplicitSignatureOption(string timeout, int expectedTimeout)
        {
            // Arrange
            var args = new[]
            {
                " ",
                UpdateCommandLine.StartSelfUpdateArg,
                UpdateCommandLine.StartUpdateArg,
                UpdateCommandLine.CallingProcessIDArg + "=invalid",
                UpdateCommandLine.VerifySignaturesArg,
                UpdateCommandLine.VerifySignaturesArg + "=false",
                UpdateCommandLine.UserCancellationTimeoutArg + "=" + timeout,
            };

            // Act
            var options = UpdaterArgumentParser.Parse(args);

            // Assert
            Assert.AreEqual(UpdaterLaunchMode.StartSelfUpdate, options.Mode);
            Assert.AreEqual(expectedTimeout, options.UserCancellationTimeoutSeconds);
            Assert.IsNull(options.CallingProcessID);
            Assert.IsFalse(options.SignatureVerification.Enabled);
            Assert.IsFalse(options.SkipUserOptOut);
        }

        /// <summary>
        /// Verifies that the updater copy requires a path identifying the installation directory.
        /// </summary>
        [TestMethod]
        public void HandoffRequiresAnInstallationDirectory()
        {
            // Arrange
            var options = new UpdaterArguments { CallingApplicationPath = "application.exe" };

            // Act and assert
            var exception = Assert.ThrowsExactly<InvalidOperationException>(() => UpdaterArgumentParser.CreateSelfUpdateArguments(options));

            // Assert
            StringAssert.Contains(exception.Message, "Calling application directory");
        }

        #endregion
    }
}
