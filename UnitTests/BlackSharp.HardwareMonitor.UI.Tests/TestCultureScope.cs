// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Hardware.Localization;
using System.Globalization;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Restores the thread cultures and resource overrides captured by a UI test.
    /// </summary>
    internal sealed class TestCultureScope : IDisposable
    {
        #region Fields

        /// <summary>
        /// Stores the formatting culture of the test thread.
        /// </summary>
        private readonly CultureInfo _currentCulture = CultureInfo.CurrentCulture;

        /// <summary>
        /// Stores the resource culture of the test thread.
        /// </summary>
        private readonly CultureInfo _currentUICulture = CultureInfo.CurrentUICulture;

        /// <summary>
        /// Stores the process-wide default formatting culture.
        /// </summary>
        private readonly CultureInfo _defaultCulture = CultureInfo.DefaultThreadCurrentCulture;

        /// <summary>
        /// Stores the process-wide default resource culture.
        /// </summary>
        private readonly CultureInfo _defaultUICulture = CultureInfo.DefaultThreadCurrentUICulture;

        /// <summary>
        /// Stores the culture override used for hardware resource lookups.
        /// </summary>
        private readonly CultureInfo _hardwareCulture = HardwareLocalization.Culture;

        /// <summary>
        /// Stores the culture override used for application resource lookups.
        /// </summary>
        private readonly CultureInfo _resourceCulture = LanguageResources.Culture;

        #endregion

        #region Public

        /// <inheritdoc/>
        public void Dispose()
        {
            CultureInfo.DefaultThreadCurrentCulture   = _defaultCulture;
            CultureInfo.DefaultThreadCurrentUICulture = _defaultUICulture;
            CultureInfo.CurrentCulture                = _currentCulture;
            CultureInfo.CurrentUICulture              = _currentUICulture;

            HardwareLocalization.Culture = _hardwareCulture;
            LanguageResources   .Culture = _resourceCulture;
        }

        #endregion
    }
}
