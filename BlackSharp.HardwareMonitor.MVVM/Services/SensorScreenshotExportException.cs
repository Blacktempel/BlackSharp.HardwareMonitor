// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Reports a failure writing the sensor screenshot in a hardware export.
    /// </summary>
    public sealed class SensorScreenshotExportException : Exception
    {
        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="SensorScreenshotExportException"/> class.
        /// </summary>
        /// <param name="innerException">The rendering or file error that caused the failure.</param>
        public SensorScreenshotExportException(Exception innerException)
            : base("The sensor screenshot could not be exported.", innerException)
        {
        }

        #endregion
    }
}
