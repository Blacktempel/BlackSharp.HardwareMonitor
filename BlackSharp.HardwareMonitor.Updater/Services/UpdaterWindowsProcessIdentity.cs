// SPDX-License-Identifier: MPL-2.0

using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;

namespace BlackSharp.HardwareMonitor.Updater.Services
{
    /// <summary>
    /// Reads process identities from Windows image and named pipe handles.
    /// </summary>
    internal static class UpdaterWindowsProcessIdentity
    {
        #region Fields

        /// <summary>
        /// Names the library that supplies the Windows process and pipe queries.
        /// </summary>
        private const string LibraryName = "kernel32.dll";

        /// <summary>
        /// Grants access to the process image path.
        /// </summary>
        private const uint QueryLimitedInformation = 0x1000;

        /// <summary>
        /// Identifies a process that has not exited.
        /// </summary>
        private const uint StillActive = 259;

        /// <summary>
        /// Identifies the error returned for a process identifier that is no longer valid.
        /// </summary>
        private const int InvalidParameter = 87;

        /// <summary>
        /// Sets the image path buffer capacity in UTF-16 code units.
        /// </summary>
        private const int ImagePathCapacity = 32768;

        /// <summary>
        /// Sets the interval between service exit status queries.
        /// </summary>
        private static readonly TimeSpan s_exitPollInterval = TimeSpan.FromMilliseconds(50);

        #endregion

        #region Imports

        /// <summary>
        /// Opens a process with the specified access rights.
        /// </summary>
        [DllImport(LibraryName, SetLastError = true)]
        private static extern SafeProcessHandle OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, int processID);

        /// <summary>
        /// Reads the termination status of a process.
        /// </summary>
        [DllImport(LibraryName, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetExitCodeProcess(SafeProcessHandle process, out uint exitCode);

        /// <summary>
        /// Reads the Win32 path of a process image.
        /// </summary>
        [DllImport(LibraryName, CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, StringBuilder imagePath, ref uint length);

        /// <summary>
        /// Reads the server process identifier from a connected named pipe.
        /// </summary>
        [DllImport(LibraryName, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out int processID);

        #endregion

        #region Internal

        /// <summary>
        /// Opens a process with limited query access.
        /// </summary>
        /// <param name="processID">The process identifier.</param>
        /// <returns>The process handle, or <see langword="null"/> when the identifier is no longer valid.</returns>
        /// <exception cref="Win32Exception">The process could not be opened.</exception>
        internal static SafeProcessHandle TryOpenProcess(int processID)
        {
            var handle = OpenProcess(QueryLimitedInformation, false, processID);

            if (!handle.IsInvalid)
            {
                return handle;
            }

            var error = Marshal.GetLastPInvokeError();
            handle.Dispose();

            if (error == InvalidParameter)
            {
                return null;
            }

            throw new Win32Exception(error, "The monitoring service process could not be opened.");
        }

        /// <summary>
        /// Reads the executable path from a process handle.
        /// </summary>
        /// <param name="handle">The process handle with limited query access.</param>
        /// <returns>The executable path reported by Windows.</returns>
        /// <exception cref="Win32Exception">The executable path could not be queried.</exception>
        internal static string GetImagePath(SafeProcessHandle handle)
        {
            var path   = new StringBuilder(ImagePathCapacity);
            var length = (uint)path.Capacity;

            if (!QueryFullProcessImageName(handle, 0, path, ref length))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "The monitoring service executable path could not be read.");
            }

            return path.ToString();
        }

        /// <summary>
        /// Checks the termination status of a process.
        /// </summary>
        /// <param name="handle">The process handle with limited query access.</param>
        /// <returns>Whether the process has terminated.</returns>
        /// <exception cref="Win32Exception">The termination status could not be queried.</exception>
        internal static bool HasExited(SafeProcessHandle handle)
        {
            if (!GetExitCodeProcess(handle, out var exitCode))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "The monitoring service exit status could not be read.");
            }

            return exitCode != StillActive;
        }

        /// <summary>
        /// Polls a process handle for termination using limited query access.
        /// </summary>
        /// <param name="handle">The process handle with limited query access.</param>
        /// <param name="cancellationToken">Cancels the exit wait.</param>
        /// <returns>A task that completes when the process terminates.</returns>
        internal static async Task WaitForExitAsync(SafeProcessHandle handle, CancellationToken cancellationToken)
        {
            // Query the same process handle on each poll.
            while (!HasExited(handle))
            {
                await Task.Delay(s_exitPollInterval, cancellationToken).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Reads the operating-system identity of the connected named pipe server.
        /// </summary>
        /// <param name="pipe">The connected client pipe.</param>
        /// <returns>The server process identifier reported by Windows.</returns>
        /// <exception cref="Win32Exception">The server process identifier could not be read.</exception>
        internal static int GetServerProcessID(NamedPipeClientStream pipe)
        {
            return GetNamedPipeServerProcessId(pipe.SafePipeHandle, out var processID)
                 ? processID
                 : throw new Win32Exception(Marshal.GetLastPInvokeError(), "The local monitoring service pipe could not be identified.");
        }

        #endregion
    }
}
