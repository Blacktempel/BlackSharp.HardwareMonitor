// SPDX-License-Identifier: MPL-2.0

using System.Runtime.InteropServices;

namespace BlackSharp.HardwareMonitor.Service.Interop.Linux.Structures
{
    /// <summary>
    /// Exposes the Linux x64 stat fields used to validate configuration ownership and file identity.
    /// </summary>
    /// <remarks>
    /// The 144-byte layout and field offsets are shared by the glibc and musl x64 implementations.
    /// </remarks>
    [StructLayout(LayoutKind.Explicit, Size = 144)]
    internal struct LinuxFileStatus
    {
        #region Fields

        /// <summary>
        /// Stores the number of hard links that reference the opened inode.
        /// </summary>
        [FieldOffset(16)]
        internal ulong LinkCount;

        /// <summary>
        /// Stores the file type and Unix permission bits.
        /// </summary>
        [FieldOffset(24)]
        internal uint Mode;

        /// <summary>
        /// Stores the owning user's numeric identifier.
        /// </summary>
        [FieldOffset(28)]
        internal uint UserID;

        /// <summary>
        /// Stores the owning group's numeric identifier.
        /// </summary>
        [FieldOffset(32)]
        internal uint GroupID;

        #endregion
    }
}
