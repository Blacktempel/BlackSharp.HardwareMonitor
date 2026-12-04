// SPDX-License-Identifier: MPL-2.0

using System.Globalization;

namespace BlackSharp.HardwareMonitor.MVVM.Tests
{
    /// <summary>
    /// Temporarily applies a deterministic culture and restores the original culture when disposed.
    /// </summary>
    sealed class TemporaryCulture : IDisposable
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="TemporaryCulture"/> class.
        /// </summary>
        /// <param name="cultureName">The culture name to apply.</param>
        public TemporaryCulture(string cultureName)
        {
            _originalCulture   = CultureInfo.CurrentCulture;
            _originalUICulture = CultureInfo.CurrentUICulture;

            var culture = CultureInfo.GetCultureInfo(cultureName);

            CultureInfo.CurrentCulture   = culture;
            CultureInfo.CurrentUICulture = culture;
        }

        #endregion

        #region Fields

        private readonly CultureInfo _originalCulture;
        private readonly CultureInfo _originalUICulture;

        #endregion

        #region Public

        /// <inheritdoc/>
        public void Dispose()
        {
            CultureInfo.CurrentCulture   = _originalCulture;
            CultureInfo.CurrentUICulture = _originalUICulture;
        }

        #endregion
    }
}
