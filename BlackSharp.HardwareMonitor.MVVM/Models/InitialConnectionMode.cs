// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Models
{
    /// <summary>
    /// Specifies which type of connection should be prepared during the initial application setup.
    /// </summary>
    public enum InitialConnectionMode
    {
        /// <summary>
        /// Creates a connection to the hardware monitor service on the current system.
        /// </summary>
        Local,

        /// <summary>
        /// Opens the connection editor for a remote profile.
        /// </summary>
        Remote,
    }
}
