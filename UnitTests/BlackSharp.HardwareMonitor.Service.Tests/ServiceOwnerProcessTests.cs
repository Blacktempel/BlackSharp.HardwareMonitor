// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Processes;
using System.Diagnostics;

namespace BlackSharp.HardwareMonitor.Service.Tests
{
    /// <summary>
    /// Verifies the service's owner identity parsing and process wait behavior.
    /// </summary>
    [TestClass]
    public sealed class ServiceOwnerProcessTests
    {
        #region Public

        /// <summary>
        /// Verifies case-insensitive switches and preservation of a 64-bit process start identity.
        /// </summary>
        [TestMethod]
        public void ParseOwnerIdentityKeepsSuppliedIDAndStartIdentity()
        {
            // Arrange
            string[] args = ["--config", "service.json", "--OWNER-PROCESS-ID", "123", "--owner-process-start-identity", "17379360000000000"];

            // Act
            var found = Program.TryGetOwnerProcessIdentity(args, out var owner);

            // Assert
            Assert.IsTrue(found);
            Assert.IsNotNull(owner);
            Assert.AreEqual(123, owner.ProcessID);
            Assert.AreEqual(17379360000000000L, owner.StartIdentity);
        }

        /// <summary>
        /// Verifies that a missing or invalid optional start identity preserves the process ID.
        /// </summary>
        /// <param name="startIdentity">The argument value, or null when not specified.</param>
        [DataRow(null)]
        [DataRow("invalid")]
        [TestMethod]
        public void ParseOwnerIdentityAllowsProcessIDWithoutStartIdentity(string startIdentity)
        {
            // Arrange
            var args = startIdentity == null
                ? new[] { "--owner-process-id", "123" }
                : new[] { "--owner-process-id", "123", "--owner-process-start-identity", startIdentity };

            // Act
            var found = Program.TryGetOwnerProcessIdentity(args, out var owner);

            // Assert
            Assert.IsTrue(found);
            Assert.IsNotNull(owner);
            Assert.AreEqual(123, owner.ProcessID);
            Assert.IsNull(owner.StartIdentity);
        }

        /// <summary>
        /// Verifies that a missing or invalid process ID cannot identify the owner.
        /// </summary>
        /// <param name="processID">The command-line value, or null when not supplied.</param>
        [DataRow(null)]
        [DataRow("0")]
        [DataRow("-1")]
        [DataRow("2147483648")]
        [DataRow("invalid")]
        [TestMethod]
        public void ParseOwnerIdentityRejectsInvalidProcessIDs(string processID)
        {
            // Arrange
            var args = processID == null
                ? new[] { "--owner-process-id" }
                : new[] { "--owner-process-id", processID };

            // Act
            var found = Program.TryGetOwnerProcessIdentity(args, out var owner);

            // Assert
            Assert.IsFalse(found);
            Assert.IsNull(owner);
        }

        /// <summary>
        /// Verifies that the service does not wait for a process with a different start identity.
        /// </summary>
        [TestMethod]
        public async Task WaitIgnoresReusedOwnerProcessID()
        {
            // Arrange
            using var process      = Process.GetCurrentProcess();
            using var cancellation = new CancellationTokenSource();

            Assert.IsTrue(ProcessStartIdentity.TryGet(process, out var startIdentity));

            var owner = new Program.OwnerProcessIdentity
            {
                ProcessID     = process.Id,
                StartIdentity = startIdentity - 1,
            };

            // Act
            var waitTask = Program.WaitForOwnerProcessExitAsync(owner, cancellation.Token);
            var ignored = waitTask.IsCompletedSuccessfully;

            cancellation.Cancel();
            await waitTask;

            // Assert
            Assert.IsTrue(ignored);
        }

        /// <summary>
        /// Verifies that cancellation interrupts a pending wait on the running owner.
        /// </summary>
        [TestMethod]
        public async Task WaitReturnsWhenCanceledForTheRunningOwner()
        {
            // Arrange
            using var cancellation = new CancellationTokenSource();
            var owner = new Program.OwnerProcessIdentity { ProcessID = Environment.ProcessId };

            // Act
            var waitTask = Program.WaitForOwnerProcessExitAsync(owner, cancellation.Token);
            var wasPending = !waitTask.IsCompleted;

            cancellation.Cancel();
            await waitTask;

            // Assert
            Assert.IsTrue(wasPending);
        }

        #endregion
    }
}
