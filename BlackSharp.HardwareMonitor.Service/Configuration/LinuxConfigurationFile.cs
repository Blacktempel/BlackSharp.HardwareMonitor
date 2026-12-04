// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Service.Interop.Linux.Native;
using BlackSharp.HardwareMonitor.Service.Interop.Linux.Structures;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using CoreLibC = BlackSharp.Core.Interop.Linux.Native.LibC;

#pragma warning disable CA1416 // This call site is reachable on all platforms.

namespace BlackSharp.HardwareMonitor.Service.Configuration
{
    /// <summary>
    /// Keeps privileged file metadata changes attached to the opened inode.
    /// </summary>
    internal sealed class LinuxConfigurationFile
    {
        #region Constructor

        /// <summary>
        /// Selects the operations used for descriptor-relative configuration access.
        /// </summary>
        /// <param name="operations">The Linux file operations.</param>
        internal LinuxConfigurationFile(LinuxConfigurationFileOperations operations)
        {
            _operations = operations ?? throw new ArgumentNullException(nameof(operations));
        }

        #endregion

        #region Fields

        /// <summary>
        /// Provides the descriptor operations for this configuration file service.
        /// </summary>
        private readonly LinuxConfigurationFileOperations _operations;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the configuration file service bound to Linux system calls.
        /// </summary>
        internal static LinuxConfigurationFile Native { get; } = new(new LinuxConfigurationFileOperations());

        #endregion

        #region Internal

        /// <summary>
        /// Opens the configuration directory, creating missing components and reads its owner UID.
        /// </summary>
        /// <param name="path">The configuration directory path.</param>
        /// <returns>The directory owner's numeric UID.</returns>
        /// <exception cref="IOException">A directory component is unsafe or a native file operation fails.</exception>
        internal uint GetDirectoryOwner(string path)
        {
            using var directory = OpenDirectory(path, true);
            return GetStatus(directory).UserID;
        }

        /// <summary>
        /// Reads UTF-8 text from a regular, single-link file in a pinned directory.
        /// </summary>
        /// <param name="path">The configuration file path.</param>
        /// <returns>The file contents, or <see langword="null"/> if the entry is missing.</returns>
        internal string Read(string path)
        {
            var fullPath      = Path.GetFullPath(path);
            var directoryPath = Path.GetDirectoryName(fullPath)
                ?? throw new InvalidOperationException("The configuration directory is unavailable.");

            using var directory = OpenDirectory(directoryPath, true);
            using var file      = OpenFile(directory, Path.GetFileName(fullPath), true);

            if (file == null)
            {
                return null;
            }

            ValidateRegularFile(GetStatus(file));

            using var stream = new FileStream(file, FileAccess.Read);
            using var reader = new StreamReader(stream, Encoding.UTF8);

            return reader.ReadToEnd();
        }

        /// <summary>
        /// Restores a local data file's ownership through its opened descriptor and a pinned parent directory.
        /// </summary>
        /// <param name="path">The local data file whose permissions must remain private to the parent owner.</param>
        /// <exception cref="IOException">The file cannot be safely opened or is not a single-link regular file.</exception>
        internal void EnsureLocalDataFileOwnership(string path)
        {
            var fullPath      = Path.GetFullPath(path);
            var directoryPath = Path.GetDirectoryName(fullPath)
                ?? throw new InvalidOperationException("The application data directory is unavailable.");

            using var directory = OpenDirectory(directoryPath, false);
            using var file      = OpenFile(directory, Path.GetFileName(fullPath), true);

            if (file == null)
            {
                return;
            }

            var owner  = GetStatus(directory);
            var status = GetStatus(file);

            ValidateRegularFile(status);
            ApplyOwnerAndMode(file, status, owner);
        }

        /// <summary>
        /// Writes configuration to a private inode and atomically publishes it in the pinned destination directory.
        /// </summary>
        /// <param name="path">The configuration file to replace.</param>
        /// <param name="content">The complete serialized configuration.</param>
        /// <param name="useDirectoryOwner">When true, uses the parent directory owner. Otherwise preserves the existing file owner.</param>
        /// <exception cref="IOException">A path component is unsafe or a native file operation fails.</exception>
        internal void Write(string path, string content, bool useDirectoryOwner = false)
        {
            var fullPath      = Path.GetFullPath(path);
            var directoryPath = Path.GetDirectoryName(fullPath)
                ?? throw new InvalidOperationException("The service configuration directory is unavailable.");

            var name = Path.GetFileName(fullPath);

            using var directory = OpenDirectory(directoryPath, true);
            var owner = GetStatus(directory);

            using (var existing = OpenFile(directory, name, true))
            {
                if (existing != null)
                {
                    var existingStatus = GetStatus(existing);

                    ValidateRegularFile(existingStatus);

                    if (!useDirectoryOwner)
                    {
                        owner = existingStatus;
                    }
                }
            }

            var stagingName = "." + name + "." + Guid.NewGuid().ToString("N") + ".tmp";

            var error = _operations.MakeDirectoryAt(directory, stagingName, LibC.PrivateDirectoryMode);

            if (error != 0)
            {
                throw NativeError("create a private configuration staging directory", error);
            }

            try
            {
                error = _operations.OpenAt(
                    directory, stagingName, CoreLibC.O_RDONLY | LibC.DirectoryFlag | LibC.NoFollow | CoreLibC.O_CLOEXEC, 0,
                    out var staging);

                if (error != 0)
                {
                    throw NativeError("open the configuration staging directory", error);
                }

                using var stagingLease = staging;
                var stagingStatus = GetStatus(staging);

                // A pinned private directory keeps the unpublished file's name under the effective user's control.
                if (stagingStatus.UserID != _operations.GetEffectiveUserID()
                 || (stagingStatus.Mode & LibC.GroupAndOtherPermissions) != 0)
                {
                    throw new IOException("Configuration staging requires a directory private to the effective user.");
                }

                error = _operations.OpenAt(
                    staging,
                    name,
                    CoreLibC.O_WRONLY | LibC.Create | LibC.Exclusive | LibC.NoFollow | CoreLibC.O_CLOEXEC,
                    LibC.PrivateFileMode,
                    out var temporary);

                if (error != 0)
                {
                    throw NativeError("create a private temporary configuration file", error);
                }

                try
                {
                    using var temporaryLease = temporary;
                    using var stream = new FileStream(temporary, FileAccess.Write, 4096, false);

                    using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 4096, true))
                    {
                        writer.Write(content);
                        writer.Flush();
                    }

                    stream.Flush(true);
                    ApplyOwnerAndMode(temporary, GetStatus(temporary), owner);

                    // renameat replaces the directory entry itself.
                    error = _operations.RenameAt(staging, name, directory, name);

                    if (error != 0)
                    {
                        throw NativeError("publish the service configuration", error);
                    }
                }
                finally
                {
                    _operations.UnlinkAt(staging, name, 0);
                }
            }
            finally
            {
                _operations.UnlinkAt(directory, stagingName, LibC.RemoveDirectory);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Applies the recorded owner and private permissions to the same inode that was validated.
        /// </summary>
        /// <param name="file">The pinned configuration file.</param>
        /// <param name="status">The current file metadata.</param>
        /// <param name="owner">The metadata supplying the required owner and group.</param>
        private void ApplyOwnerAndMode(SafeFileHandle file, LinuxFileStatus status, LinuxFileStatus owner)
        {
            ValidateRegularFile(status);

            if (status.UserID != owner.UserID || status.GroupID != owner.GroupID)
            {
                var ownerError = _operations.ChangeOwner(file, owner.UserID, owner.GroupID);

                if (ownerError != 0)
                {
                    throw NativeError("restore the configuration owner", ownerError);
                }
            }

            var modeError = _operations.ChangeMode(file, LibC.PrivateFileMode);

            if (modeError != 0)
            {
                throw NativeError("secure the configuration permissions", modeError);
            }
        }

        /// <summary>
        /// Opens every directory component and keeps the final directory pinned.
        /// </summary>
        /// <param name="path">The absolute configuration directory path.</param>
        /// <param name="create">Whether missing directory components may be created with private permissions.</param>
        /// <returns>An owning handle for the final directory.</returns>
        /// <exception cref="PlatformNotSupportedException">The native stat layout is unsupported on this architecture.</exception>
        /// <exception cref="IOException">A directory component cannot be opened safely.</exception>
        private SafeFileHandle OpenDirectory(string path, bool create)
        {
            if (RuntimeInformation.ProcessArchitecture != Architecture.X64)
            {
                throw new PlatformNotSupportedException("Linux configuration persistence requires x64.");
            }

            var directoryFlags = CoreLibC.O_RDONLY | LibC.DirectoryFlag | LibC.NoFollow | CoreLibC.O_CLOEXEC;

            var error = _operations.OpenRoot(directoryFlags, out var directory);

            if (error != 0)
            {
                throw NativeError("open the filesystem root", error);
            }

            try
            {
                // Open each directory component in the path, creating missing components if allowed.
                foreach (var component in Path.GetFullPath(path).Split('/', StringSplitOptions.RemoveEmptyEntries))
                {
                    error = _operations.OpenAt(directory, component, directoryFlags, 0, out var next);

                    if (error == LibC.NotFound && create)
                    {
                        var createError = _operations.MakeDirectoryAt(directory, component, LibC.PrivateDirectoryMode);

                        if (createError != 0 && createError != LibC.AlreadyExists)
                        {
                            throw NativeError("create the configuration directory", createError);
                        }

                        error = _operations.OpenAt(directory, component, directoryFlags, 0, out next);
                    }

                    if (error != 0)
                    {
                        throw NativeError("open a configuration directory without following links", error);
                    }

                    directory.Dispose();
                    directory = next;
                }

                return directory;
            }
            catch
            {
                directory.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Opens a configuration entry.
        /// </summary>
        /// <param name="directory">The pinned directory containing the entry.</param>
        /// <param name="name">The configuration filename.</param>
        /// <param name="allowMissing">Whether a missing entry is an acceptable result.</param>
        /// <returns>The owning file handle, or <see langword="null"/> when a missing entry is allowed.</returns>
        private SafeFileHandle OpenFile(SafeFileHandle directory, string name, bool allowMissing)
        {
            var flags = CoreLibC.O_RDONLY | LibC.NoFollow | CoreLibC.O_NONBLOCK | CoreLibC.O_CLOEXEC;
            var error = _operations.OpenAt(directory, name, flags, 0, out var file);

            if (error == 0)
            {
                return file;
            }

            if (allowMissing && error == LibC.NotFound)
            {
                return null;
            }

            throw NativeError("open a configuration file", error);
        }

        /// <summary>
        /// Reads metadata for an opened inode.
        /// </summary>
        /// <param name="file">The opened file or directory.</param>
        /// <returns>The metadata associated with the descriptor.</returns>
        private LinuxFileStatus GetStatus(SafeFileHandle file)
        {
            var error = _operations.GetFileStatus(file, out var status);

            if (error != 0)
            {
                throw NativeError("read configuration file metadata", error);
            }

            return status;
        }

        /// <summary>
        /// Rejects special files and hard-linked files before privileged metadata changes.
        /// </summary>
        /// <param name="status">The metadata read from the opened descriptor.</param>
        /// <exception cref="IOException">The inode is not a regular file with exactly one hard link.</exception>
        private static void ValidateRegularFile(LinuxFileStatus status)
        {
            if ((status.Mode & LibC.FileTypeMask) != LibC.RegularFileType || status.LinkCount != 1)
            {
                throw new IOException("Configuration data must be a regular file with exactly one hard link.");
            }
        }

        /// <summary>
        /// Wraps a native error in a configuration-specific I/O exception.
        /// </summary>
        /// <param name="action">The file operation that failed.</param>
        /// <param name="error">The native error number reported by the operation.</param>
        /// <returns>An I/O exception retaining the original native error.</returns>
        private static IOException NativeError(string action, int error)
        {
            return new IOException("Could not " + action + ".", new Win32Exception(error));
        }

        #endregion
    }
}

#pragma warning restore CA1416
