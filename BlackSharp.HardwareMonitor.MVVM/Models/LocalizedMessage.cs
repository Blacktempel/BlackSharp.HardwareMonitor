// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Localization;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.Models
{
    /// <summary>
    /// Stores a resource key and formatting arguments for a presentation message.
    /// </summary>
    internal sealed class LocalizedMessage
    {
        #region Constructor

        /// <summary>
        /// Stores the lookup key and its formatting arguments.
        /// </summary>
        /// <param name="key">The key in the application resources.</param>
        /// <param name="arguments">The values for any format placeholders.</param>
        public LocalizedMessage(string key, params object[] arguments)
        {
            _key       = key;
            _arguments = arguments;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Identifies the resource that supplies the message.
        /// </summary>
        private readonly string _key;

        /// <summary>
        /// Contains the values inserted into the localized message.
        /// </summary>
        private readonly object[] _arguments;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the message in the current application culture.
        /// </summary>
        public string Text
        {
            get
            {
                var format = LanguageResources.ResourceManager.GetString(_key, LanguageResources.Culture) ?? string.Empty;

                return _arguments.Length == 0 ? format : string.Format(Culture.GetCurrent(), format, _arguments);
            }
        }

        #endregion
    }
}
