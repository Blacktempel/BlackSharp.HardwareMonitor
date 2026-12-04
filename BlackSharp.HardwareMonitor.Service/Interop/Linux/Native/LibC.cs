// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Service.Interop.Linux.Structures;
using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;

namespace BlackSharp.HardwareMonitor.Service.Interop.Linux.Native
{
    /// <summary>
    /// Provides descriptor-relative Linux file operations for privileged configuration persistence.
    /// </summary>
    internal static class LibC
    {
        #region Fields

        /// <summary>
        /// Identifies the platform C library that exports the file-system operations.
        /// </summary>
        private const string LibraryName = "libc";

        /// <summary>
        /// Requires the opened path to identify a directory.
        /// </summary>
        internal const int DirectoryFlag = 0x10000;

        /// <summary>
        /// Rejects symbolic links in the final path component.
        /// </summary>
        internal const int NoFollow = 0x20000;

        /// <summary>
        /// Creates a missing file.
        /// </summary>
        internal const int Create = 0x40;

        /// <summary>
        /// Requires creation of a new directory entry.
        /// </summary>
        internal const int Exclusive = 0x80;

        /// <summary>
        /// Indicates that the requested directory entry does not exist.
        /// </summary>
        internal const int NotFound = 2;

        /// <summary>
        /// Indicates that a directory entry already exists.
        /// </summary>
        internal const int AlreadyExists = 17;

        /// <summary>
        /// Makes unlinkat remove an empty directory.
        /// </summary>
        internal const int RemoveDirectory = 0x200;

        /// <summary>
        /// Grants the owner read and write access to a file (0600).
        /// </summary>
        internal const uint PrivateFileMode = 0x180;

        /// <summary>
        /// Grants the owner full directory access (0700).
        /// </summary>
        internal const uint PrivateDirectoryMode = 0x1c0;

        /// <summary>
        /// Selects the group and other permission bits (0077).
        /// </summary>
        internal const uint GroupAndOtherPermissions = 0x3f;

        /// <summary>
        /// Selects the file-type bits from a stat mode value.
        /// </summary>
        internal const uint FileTypeMask = 0xf000;

        /// <summary>
        /// Identifies an ordinary file in a stat mode value.
        /// </summary>
        internal const uint RegularFileType = 0x8000;

        #endregion

        #region Imports

        /// <summary>
        /// Opens a directory entry relative to an already opened directory descriptor.
        /// </summary>
        /// <param name="directory">The pinned parent directory.</param>
        /// <param name="path">The directory entry to open.</param>
        /// <param name="flags">The native open flags.</param>
        /// <param name="mode">The permissions used if a file is created.</param>
        /// <returns>The opened descriptor, or a negative value on failure.</returns>
        [DllImport(LibraryName, EntryPoint = "openat", SetLastError = true)]
        internal static extern int OpenAt(SafeFileHandle directory, string path, int flags, uint mode);

        /// <summary>
        /// Sets the process file creation mask and returns the previous value.
        /// </summary>
        [DllImport(LibraryName, EntryPoint = "umask")]
        internal static extern uint SetFileCreationMask(uint mask);

        /// <summary>
        /// Creates a child directory relative to a pinned parent directory.
        /// </summary>
        /// <param name="directory">The pinned parent directory.</param>
        /// <param name="path">The name of the directory to create.</param>
        /// <param name="mode">The new directory's Unix permissions.</param>
        /// <returns>Zero on success; otherwise, a native error result.</returns>
        [DllImport(LibraryName, EntryPoint = "mkdirat", SetLastError = true)]
        internal static extern int MakeDirectoryAt(SafeFileHandle directory, string path, uint mode);

        /// <summary>
        /// Reads metadata for the inode referenced by an opened descriptor.
        /// </summary>
        /// <param name="file">The descriptor whose inode is inspected.</param>
        /// <param name="status">Receives the Linux x64 stat metadata.</param>
        /// <returns>Zero on success; otherwise, a native error result.</returns>
        [DllImport(LibraryName, EntryPoint = "fstat", SetLastError = true)]
        internal static extern int GetFileStatus(SafeFileHandle file, out LinuxFileStatus status);

        /// <summary>
        /// Changes the owner and group of the inode referenced by an opened descriptor.
        /// </summary>
        /// <param name="file">The descriptor whose inode is updated.</param>
        /// <param name="userID">The required user identifier.</param>
        /// <param name="groupID">The required group identifier.</param>
        /// <returns>Zero on success; otherwise, a native error result.</returns>
        [DllImport(LibraryName, EntryPoint = "fchown", SetLastError = true)]
        internal static extern int ChangeOwner(SafeFileHandle file, uint userID, uint groupID);

        /// <summary>
        /// Changes permission bits on the inode referenced by an opened descriptor.
        /// </summary>
        /// <param name="file">The descriptor whose inode is updated.</param>
        /// <param name="mode">The required Unix permission bits.</param>
        /// <returns>Zero on success; otherwise, a native error result.</returns>
        [DllImport(LibraryName, EntryPoint = "fchmod", SetLastError = true)]
        internal static extern int ChangeMode(SafeFileHandle file, uint mode);

        /// <summary>
        /// Atomically renames an entry between pinned directory descriptors.
        /// </summary>
        /// <param name="oldDirectory">The pinned source directory.</param>
        /// <param name="oldName">The entry to rename.</param>
        /// <param name="newDirectory">The pinned destination directory.</param>
        /// <param name="newName">The destination entry to replace.</param>
        /// <returns>Zero on success; otherwise, a native error result.</returns>
        [DllImport(LibraryName, EntryPoint = "renameat", SetLastError = true)]
        internal static extern int RenameAt(
            SafeFileHandle oldDirectory,
            string oldName,
            SafeFileHandle newDirectory,
            string newName);

        /// <summary>
        /// Removes an entry relative to a pinned directory.
        /// </summary>
        /// <param name="directory">The pinned parent directory.</param>
        /// <param name="name">The directory entry to remove.</param>
        /// <param name="flags">The native unlink flags.</param>
        /// <returns>Zero on success; otherwise, a native error result.</returns>
        [DllImport(LibraryName, EntryPoint = "unlinkat", SetLastError = true)]
        internal static extern int UnlinkAt(SafeFileHandle directory, string name, int flags);

        #endregion
    }
}
