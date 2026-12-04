// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Enums
{
    /// <summary>
    /// Defines the connection security modes available in the connection window.
    /// </summary>
    public enum ConnectionSecurityMode
    {
        /// <summary>
        /// Uses an unencrypted connection.
        /// </summary>
        Unencrypted,

        /// <summary>
        /// Uses TLS and validates the server certificate.
        /// </summary>
        TLS,

        /// <summary>
        /// Uses TLS and permits an untrusted server certificate.
        /// </summary>
        TLSAllowUntrustedCertificate,
    }
}
