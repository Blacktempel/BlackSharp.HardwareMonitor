// SPDX-License-Identifier: MPL-2.0

using System.Globalization;

namespace BlackSharp.HardwareMonitor.Localization
{
    /// <summary>
    /// Provides the culture item implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class CultureItem
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="CultureItem"/> class.
        /// </summary>
        /// <param name="culture">The culture used by the operation.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="culture"/> is <see langword="null"/>.
        /// </exception>
        public CultureItem(CultureInfo culture)
        {
            Culture = culture ?? throw new ArgumentNullException(nameof(culture));
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the culture.
        /// </summary>
        public CultureInfo Culture { get; }

        /// <summary>
        /// Gets the display name.
        /// </summary>
        public string DisplayName => IsApplicationLanguage ? Resources.Resources.UseApplicationLanguage : Culture.NativeName;

        /// <summary>
        /// Gets whether the item represents the application language preference.
        /// </summary>
        public bool IsApplicationLanguage => Name.Length == 0;

        /// <summary>
        /// Gets the name.
        /// </summary>
        public string Name => Culture.Name;

        #endregion
    }
}
