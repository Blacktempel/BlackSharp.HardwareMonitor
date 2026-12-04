// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Interop.Windows.Native;
using BlackSharp.Core.Interop.Windows.Structures;
using BlackSharp.Platform.Startup.Models;
using BlackSharp.Platform.Startup.Platform.Linux;
using BlackSharp.Platform.Startup.Platform.Windows;
using Microsoft.Win32.TaskScheduler;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

#pragma warning disable CA1416 // This call site is reachable on all platforms.

namespace BlackSharp.HardwareMonitor.Service.Startup
{
    /// <summary>
    /// Owns the operating-system registration and session handles used by tray startup.
    /// </summary>
    internal class HardwareMonitorTrayStartupPlatform
    {
        #region Properties

        /// <summary>
        /// Gets whether Windows task registration is available.
        /// </summary>
        internal virtual bool IsWindows => PlatformOperatingSystem.IsWindows();

        /// <summary>
        /// Gets whether Linux desktop autostart is available.
        /// </summary>
        internal virtual bool IsLinux => PlatformOperatingSystem.IsLinux();

        /// <summary>
        /// Gets the directory containing the service and tray programs.
        /// </summary>
        internal virtual string ProgramDirectory => AppContext.BaseDirectory;

        #endregion

        #region Internal

        /// <summary>
        /// Creates or removes a login task for authenticated Windows users.
        /// </summary>
        /// <param name="name">The service-specific task name.</param>
        /// <param name="displayName">The task description.</param>
        /// <param name="command">The tray command, or null for removal.</param>
        /// <param name="enabled">Whether to enable the task.</param>
        [ExcludeFromCodeCoverage]
        internal virtual void RegisterWindowsTask(string name, string displayName, StartupCommand command, bool enabled)
        {
            // S-1-5-11 is the authenticated Windows users group.
            WindowsTaskStartupRegistration.SetGroupLoginTaskEnabled(name, displayName, command, "S-1-5-11", enabled);
        }

        /// <summary>
        /// Creates or removes a system-wide Linux desktop autostart entry.
        /// </summary>
        /// <param name="path">The service-specific desktop entry path.</param>
        /// <param name="displayName">The tray display name.</param>
        /// <param name="command">The tray command, or null for removal.</param>
        /// <param name="enabled">Whether to enable the entry.</param>
        [ExcludeFromCodeCoverage]
        internal virtual void RegisterLinuxEntry(string path, string displayName, StartupCommand command, bool enabled)
        {
            LinuxDesktopAutostartRegistration.SetEnabled(path, displayName, command, enabled, worldReadable: true);
        }

        /// <summary>
        /// Copies the identifiers and activity states reported by Windows Terminal Services.
        /// </summary>
        /// <returns>The recorded session identifiers and states.</returns>
        [ExcludeFromCodeCoverage]
        internal virtual IReadOnlyList<WindowsSession> GetWindowsSessions()
        {
            if (!WtsApi32.WTSEnumerateSessions(IntPtr.Zero, 0, 1, out var pointer, out var count))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            try
            {
                var size     = Marshal.SizeOf<WtsSessionInfo>();
                var sessions = new WindowsSession[count];

                // Copy each session's numeric fields from the Terminal Services array.
                for (int index = 0; index < count; ++index)
                {
                    var source = Marshal.PtrToStructure<WtsSessionInfo>(IntPtr.Add(pointer, index * size));

                    sessions[index] = new WindowsSession(source.SessionID, source.State);
                }

                return sessions;
            }
            finally
            {
                WtsApi32.WTSFreeMemory(pointer);
            }
        }

        /// <summary>
        /// Opens a registered task and its scheduler connection.
        /// </summary>
        /// <param name="name">The registered task name.</param>
        /// <returns>The owned task handle.</returns>
        [ExcludeFromCodeCoverage]
        internal virtual IWindowsTask OpenWindowsTask(string name)
        {
            return new WindowsTask(name);
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Identifies one Windows desktop session.
        /// </summary>
        /// <param name="ID">The Terminal Services session identifier.</param>
        /// <param name="State">The Terminal Services connection state.</param>
        internal readonly record struct WindowsSession(int ID, int State);

        /// <summary>
        /// Owns a scheduler task used to launch the tray in active sessions.
        /// </summary>
        internal interface IWindowsTask : IDisposable
        {
            /// <summary>
            /// Starts the tray task in the identified session.
            /// </summary>
            /// <param name="sessionID">The desktop session identifier.</param>
            void Run(int sessionID);
        }

        /// <summary>
        /// Holds the Windows task and scheduler connection for session launches.
        /// </summary>
        [ExcludeFromCodeCoverage]
        private sealed class WindowsTask : IWindowsTask
        {
            #region Constructor

            /// <summary>
            /// Opens the task from the Windows scheduler.
            /// </summary>
            /// <param name="name">The registered task name.</param>
            internal WindowsTask(string name)
            {
                _scheduler = new TaskService();

                try
                {
                    _task = _scheduler.GetTask(name);
                }
                catch
                {
                    _scheduler.Dispose();
                    throw;
                }
            }

            #endregion

            #region Fields

            /// <summary>
            /// Holds the scheduler connection.
            /// </summary>
            private readonly TaskService _scheduler;

            /// <summary>
            /// Holds the registered tray task.
            /// </summary>
            private readonly Microsoft.Win32.TaskScheduler.Task _task;

            #endregion

            #region Public

            /// <inheritdoc/>
            public void Run(int sessionID)
            {
                using var runningTask = _task.RunEx(TaskRunFlags.UseSessionId, sessionID, null);
            }

            /// <inheritdoc/>
            public void Dispose()
            {
                try
                {
                    _task?.Dispose();
                }
                finally
                {
                    _scheduler.Dispose();
                }
            }

            #endregion
        }

        #endregion
    }
}

#pragma warning restore CA1416
