// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Service.Interop.Linux.Native;
using BlackSharp.HardwareMonitor.Service.Interop.Linux.Structures;
using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;
using CoreLibC = BlackSharp.Core.Interop.Linux.Native.LibC;

namespace BlackSharp.HardwareMonitor.Service.Configuration
{
    /// <summary>
    /// Opens Linux file descriptors and captures the error from each native file operation.
    /// </summary>
    internal class LinuxConfigurationFileOperations
    {
        #region Internal

        /// <summary>
        /// Opens the root directory with the supplied native flags.
        /// </summary>
        /// <param name="flags">The flags passed to open.</param>
        /// <param name="file">The owned descriptor on success, or null on failure.</param>
        /// <returns>Zero on success, otherwise the native error number.</returns>
        internal virtual int OpenRoot(int flags, out SafeFileHandle file)
        {
            return CaptureDescriptor(CoreLibC.open("/", flags), out file);
        }

        /// <summary>
        /// Opens a file or directory relative to a held directory descriptor.
        /// </summary>
        /// <param name="directory">The parent directory descriptor.</param>
        /// <param name="name">The directory entry name.</param>
        /// <param name="flags">The flags passed to openat.</param>
        /// <param name="mode">The requested mode when creating an entry.</param>
        /// <param name="file">The owned descriptor on success, or null on failure.</param>
        /// <returns>Zero on success, otherwise the native error number.</returns>
        internal virtual int OpenAt(SafeFileHandle directory, string name, int flags, uint mode, out SafeFileHandle file)
        {
            return CaptureDescriptor(LibC.OpenAt(directory, name, flags, mode), out file);
        }

        /// <summary>
        /// Creates a directory relative to the supplied directory descriptor.
        /// </summary>
        /// <param name="directory">The parent directory descriptor.</param>
        /// <param name="name">The new directory's name.</param>
        /// <param name="mode">The permission bits requested for the directory.</param>
        /// <returns>Zero on success, otherwise the native error number.</returns>
        internal virtual int MakeDirectoryAt(SafeFileHandle directory, string name, uint mode)
        {
            return CaptureError(LibC.MakeDirectoryAt(directory, name, mode));
        }

        /// <summary>
        /// Reads the inode metadata from an open descriptor.
        /// </summary>
        /// <param name="file">The file or directory descriptor.</param>
        /// <param name="status">The returned metadata.</param>
        /// <returns>Zero on success, otherwise the native error number.</returns>
        internal virtual int GetFileStatus(SafeFileHandle file, out LinuxFileStatus status)
        {
            return CaptureError(LibC.GetFileStatus(file, out status));
        }

        /// <summary>
        /// Gets the effective UID of the current process.
        /// </summary>
        /// <returns>The effective user identifier.</returns>
        internal virtual uint GetEffectiveUserID()
        {
            return CoreLibC.geteuid();
        }

        /// <summary>
        /// Changes the owner and group of an open inode.
        /// </summary>
        /// <param name="file">The inode's file descriptor.</param>
        /// <param name="userID">The requested owner.</param>
        /// <param name="groupID">The requested group.</param>
        /// <returns>Zero on success, otherwise the native error number.</returns>
        internal virtual int ChangeOwner(SafeFileHandle file, uint userID, uint groupID)
        {
            return CaptureError(LibC.ChangeOwner(file, userID, groupID));
        }

        /// <summary>
        /// Changes the permissions of an open inode.
        /// </summary>
        /// <param name="file">The inode's file descriptor.</param>
        /// <param name="mode">The requested mode.</param>
        /// <returns>Zero on success, otherwise the native error number.</returns>
        internal virtual int ChangeMode(SafeFileHandle file, uint mode)
        {
            return CaptureError(LibC.ChangeMode(file, mode));
        }

        /// <summary>
        /// Atomically moves an entry between two pinned directories.
        /// </summary>
        /// <param name="source">The source directory descriptor.</param>
        /// <param name="sourceName">The current entry name.</param>
        /// <param name="destination">The destination directory descriptor.</param>
        /// <param name="destinationName">The destination entry name.</param>
        /// <returns>Zero on success, otherwise the native error number.</returns>
        internal virtual int RenameAt(SafeFileHandle source, string sourceName, SafeFileHandle destination, string destinationName)
        {
            return CaptureError(LibC.RenameAt(source, sourceName, destination, destinationName));
        }

        /// <summary>
        /// Removes an entry relative to a pinned directory descriptor.
        /// </summary>
        /// <param name="directory">The parent directory descriptor.</param>
        /// <param name="name">The directory entry name.</param>
        /// <param name="flags">The removal flags.</param>
        internal virtual void UnlinkAt(SafeFileHandle directory, string name, int flags)
        {
            _ = LibC.UnlinkAt(directory, name, flags);
        }

        #endregion

        #region Private

        /// <summary>
        /// Takes ownership of a returned descriptor or captures the open error.
        /// </summary>
        /// <param name="descriptor">The native result of an open call.</param>
        /// <param name="file">The owned descriptor, or null if opening failed.</param>
        /// <returns>Zero on success, otherwise the native error number.</returns>
        private static int CaptureDescriptor(int descriptor, out SafeFileHandle file)
        {
            if (descriptor < 0)
            {
                file = null;

                return Marshal.GetLastPInvokeError();
            }

            file = new SafeFileHandle((IntPtr)descriptor, true);

            return 0;
        }

        /// <summary>
        /// Returns the native error when an operation reports failure.
        /// </summary>
        /// <param name="result">The status returned by the native operation.</param>
        /// <returns>Zero on success, otherwise the native error number.</returns>
        private static int CaptureError(int result)
        {
            return result == 0 ? 0 : Marshal.GetLastPInvokeError();
        }

        #endregion
    }
}
