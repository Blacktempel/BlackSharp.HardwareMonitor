// SPDX-License-Identifier: MPL-2.0

using System.Net;

namespace BlackSharp.HardwareMonitor.StreamDeck.Connections
{
    /// <summary>
    /// Describes a connection to a local or remote monitoring service.
    /// </summary>
    internal sealed class ConnectionProfile
    {
        #region Properties

        /// <summary>
        /// Gets or sets the stable profile identifier referenced by Stream Deck actions.
        /// </summary>
        public string ID { get; set; } = Guid.NewGuid().ToString("N");

        /// <summary>
        /// Gets or sets the user-visible profile name.
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the service host name or IP address.
        /// </summary>
        public string Host { get; set; } = IPAddress.Loopback.ToString();

        /// <summary>
        /// Gets or sets the service TCP port.
        /// </summary>
        public int Port { get; set; } = 48731;

        /// <summary>
        /// Gets or sets a value indicating whether TLS is required.
        /// </summary>
        public bool UseTLS { get; set; }

        /// <summary>
        /// Gets or sets a value indicating whether an untrusted TLS server certificate is accepted.
        /// </summary>
        public bool AllowUntrustedServerCertificate { get; set; }

        /// <summary>
        /// Gets or sets the DPAPI-protected authentication token for a remote profile.
        /// </summary>
        public string ProtectedAuthenticationToken { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets a value indicating whether this is the built-in local profile.
        /// </summary>
        public bool IsLocal { get; set; }

        #endregion

        #region Internal

        /// <summary>
        /// Creates a detached copy of the profile.
        /// </summary>
        /// <returns>A detached profile copy.</returns>
        internal ConnectionProfile Clone()
        {
            return new ConnectionProfile
            {
                ID                                = ID,
                Name                              = Name,
                Host                              = Host,
                Port                              = Port,
                UseTLS                            = UseTLS,
                AllowUntrustedServerCertificate   = AllowUntrustedServerCertificate,
                ProtectedAuthenticationToken      = ProtectedAuthenticationToken,
                IsLocal                           = IsLocal,
            };
        }

        #endregion
    }
}
