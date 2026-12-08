// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Tests;
using System.Globalization;
using PluginResources = BlackSharp.HardwareMonitor.StreamDeck.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.StreamDeck.Tests.Localization
{
    /// <summary>
    /// Restores the application and plugin cultures captured by a test.
    /// </summary>
    internal sealed class PluginTestCultureScope : IDisposable
    {
        #region Fields

        /// <summary>
        /// Stores the thread cultures and application resource overrides.
        /// </summary>
        private readonly TestCultureScope _applicationCulture = new();

        /// <summary>
        /// Stores the plugin resource override.
        /// </summary>
        private readonly CultureInfo _pluginCulture = PluginResources.Culture;

        #endregion

        #region Public

        /// <inheritdoc/>
        public void Dispose()
        {
            PluginResources.Culture = _pluginCulture;
            _applicationCulture.Dispose();
        }

        #endregion
    }
}
