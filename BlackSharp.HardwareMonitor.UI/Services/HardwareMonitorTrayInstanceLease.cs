// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Security.Cryptography;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Holds the mutex for a single tray instance in the current user's desktop session.
    /// </summary>
    internal sealed class HardwareMonitorTrayInstanceLease : IDisposable
    {
        #region Constructor

        /// <summary>
        /// Initializes an acquired tray instance lease.
        /// </summary>
        /// <param name="mutex">The mutex owned by the current thread.</param>
        private HardwareMonitorTrayInstanceLease(Mutex mutex)
        {
            _mutex = mutex;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Records ownership within this process because a mutex can be reacquired by its owning thread.
        /// </summary>
        private static int s_isOwned;

        /// <summary>
        /// Stores the mutex owned for the lifetime of the tray process.
        /// </summary>
        private readonly Mutex _mutex;

        /// <summary>
        /// Prevents releasing the mutex more than once.
        /// </summary>
        private int _disposed;

        #endregion

        #region Public

        /// <summary>
        /// Attempts to acquire the current desktop session.
        /// </summary>
        /// <returns>An owned lease, or <see langword="null"/> if a tray instance is already running.</returns>
        public static HardwareMonitorTrayInstanceLease TryAcquire()
        {
            return TryAcquire(null);
        }

        /// <summary>
        /// Checks whether another tray process already owns the current desktop session.
        /// </summary>
        /// <returns>Whether the tray is already running.</returns>
        public static bool IsRunning()
        {
            using var lease = TryAcquire();

            return lease == null;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            _mutex.ReleaseMutex();
            _mutex.Dispose();

            Volatile.Write(ref s_isOwned, 0);
        }

        #endregion

        #region Internal

        /// <summary>
        /// Attempts to acquire the specified desktop mutex on the current thread.
        /// </summary>
        /// <param name="mutexName">The mutex name, or <see langword="null"/> for the current desktop session.</param>
        /// <returns>An owned lease, or <see langword="null"/> when the process or mutex already holds a lease.</returns>
        internal static HardwareMonitorTrayInstanceLease TryAcquire(string mutexName)
        {
            if (Volatile.Read(ref s_isOwned) != 0)
            {
                return null;
            }

            var mutex = new Mutex(false, mutexName ?? GetMutexName());

            try
            {
                bool acquired;

                try
                {
                    acquired = mutex.WaitOne(0);
                }
                catch (AbandonedMutexException)
                {
                    // A crashed tray relinquishes its mutex; this thread now owns it.
                    acquired = true;
                }

                if (acquired)
                {
                    Volatile.Write(ref s_isOwned, 1);

                    return new HardwareMonitorTrayInstanceLease(mutex);
                }

                mutex.Dispose();

                return null;
            }
            catch
            {
                mutex.Dispose();

                throw;
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates one mutex name shared by the service and application launch paths in the same desktop session.
        /// </summary>
        /// <returns>The named mutex identifier.</returns>
        private static string GetMutexName()
        {
            var session = PlatformOperatingSystem.IsWindows()
                ? Process.GetCurrentProcess().SessionId.ToString(CultureInfo.InvariantCulture)
                : Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            var identity = Environment.UserName + "|" + session;
            var hash     = Convert.ToHexString(SHA3_512.HashData(Encoding.UTF8.GetBytes(identity)))[..32];

            return "MOSAIC-Tray-" + hash;
        }

        #endregion
    }
}
