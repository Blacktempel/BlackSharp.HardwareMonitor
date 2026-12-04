// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Security.Windows;

namespace BlackSharp.HardwareMonitor.StreamDeck.Tests.Connections
{
    /// <summary>
    /// Verifies per-user Windows token protection.
    /// </summary>
    [TestClass]
    public sealed class WindowsDataProtectorTests
    {
        #region Public

        /// <summary>
        /// Verifies encrypted storage and current-user round trips for protected text.
        /// </summary>
        [TestMethod]
        public void Protect_Secret_RoundTripsForCurrentUser()
        {
            // Arrange
            const string secret = "a-remote-token-that-must-not-be-persisted-in-plaintext";

            // Act
            var protectedValue = WindowsDataProtector.Protect(secret);
            var result         = WindowsDataProtector.Unprotect(protectedValue);

            // Assert
            Assert.AreNotEqual(secret, protectedValue);
            Assert.AreEqual(secret, result);
        }

        #endregion
    }
}
