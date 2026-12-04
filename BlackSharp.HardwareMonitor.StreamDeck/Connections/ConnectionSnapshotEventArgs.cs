// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.StreamDeck.Connections
{
    /// <summary>
    /// Supplies a profile identifier and its latest connection snapshot.
    /// </summary>
    internal sealed class ConnectionSnapshotEventArgs : EventArgs
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="ConnectionSnapshotEventArgs"/> class.
        /// </summary>
        /// <param name="profileID">The profile identifier.</param>
        /// <param name="snapshot">The published connection snapshot.</param>
        internal ConnectionSnapshotEventArgs(string profileID, ConnectionSnapshot snapshot)
        {
            ProfileID = profileID;
            Snapshot  = snapshot;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the profile identifier.
        /// </summary>
        internal string ProfileID { get; }

        /// <summary>
        /// Gets the published connection snapshot.
        /// </summary>
        internal ConnectionSnapshot Snapshot { get; }

        #endregion
    }
}
