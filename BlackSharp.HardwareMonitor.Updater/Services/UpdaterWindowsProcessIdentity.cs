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
        /// Sets the image path buffer capacity in UTF-16 code units.
        /// </summary>
        private const int ImagePathCapacity = 32768;

        #endregion

        #region Imports

        /// <summary>
        /// Opens a process with the specified access rights.
        /// </summary>
        [DllImport(LibraryName, SetLastError = true)]
        private static extern SafeProcessHandle OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, int processID);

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
        /// Reads the executable path using limited process query access.
        /// </summary>
        /// <param name="processID">The process identifier.</param>
        /// <returns>The executable path reported by Windows.</returns>
        /// <exception cref="Win32Exception">The process could not be opened or its image could not be queried.</exception>
        internal static string GetImagePath(int processID)
        {
            using var handle = OpenProcess(QueryLimitedInformation, false, processID);

            if (handle.IsInvalid)
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "The monitoring service process could not be opened.");
            }

            var path   = new StringBuilder(ImagePathCapacity);
            var length = (uint)path.Capacity;

            if (!QueryFullProcessImageName(handle, 0, path, ref length))
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "The monitoring service executable path could not be read.");
            }

            return path.ToString();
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
