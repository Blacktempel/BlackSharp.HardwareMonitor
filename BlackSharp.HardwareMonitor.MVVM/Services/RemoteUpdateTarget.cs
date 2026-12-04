// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Represents remote update target data.
    /// </summary>
    /// <param name="ID">The  identifier.</param>
    /// <param name="DisplayName">The display name used by the operation.</param>
    /// <param name="ConnectionOptions">The connection options used by the operation.</param>
    public sealed record RemoteUpdateTarget(
        string ID,
        string DisplayName,
        HardwareMonitorConnectionOptions ConnectionOptions);
}
