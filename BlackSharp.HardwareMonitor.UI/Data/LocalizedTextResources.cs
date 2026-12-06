// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using BlackSharp.HardwareMonitor.Localization;
using System.Collections;
using System.Globalization;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Data
{
    /// <summary>
    /// Exposes localized application text as Avalonia resources.
    /// </summary>
    internal sealed class LocalizedTextResources : ResourceDictionary
    {
        #region Constructor

        /// <summary>
        /// Subscribes to changes of the application culture.
        /// </summary>
        static LocalizedTextResources()
        {
            Culture.Changed += OnCultureChanged;
        }

        /// <summary>
        /// Loads text for the current application culture.
        /// </summary>
        internal LocalizedTextResources()
        {
            Refresh();
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the string keys declared in the neutral resource file.
        /// </summary>
        private static readonly string[] s_translationKeys = LanguageResources.ResourceManager
            .GetResourceSet(CultureInfo.InvariantCulture, true, true)
            .Cast<DictionaryEntry>()
            .Where(entry => entry.Value is string)
            .Select(entry => (string)entry.Key)
            .ToArray();

        #endregion

        #region Private

        /// <summary>
        /// Schedules a refresh of the current application's translation dictionary.
        /// </summary>
        /// <param name="sender">The sender of the culture change.</param>
        /// <param name="e">The event arguments.</param>
        private static void OnCultureChanged(object sender, EventArgs e)
        {
            if (Application.Current is not App app)
            {
                return;
            }

            if (app.Dispatcher.CheckAccess())
            {
                RefreshApplication(app);
            }
            else
            {
                app.Dispatcher.Post(() => RefreshApplication(app));
            }
        }

        /// <summary>
        /// Refreshes the application's translation dictionary and shortcut catalog.
        /// </summary>
        /// <param name="app">The application containing the dictionary.</param>
        private static void RefreshApplication(App app)
        {
            app.Resources.MergedDictionaries.OfType<LocalizedTextResources>().FirstOrDefault()?.Refresh();
            Global.HotKeys.RefreshLocalization();
        }

        /// <summary>
        /// Updates all translated values in one resource change.
        /// </summary>
        private void Refresh()
        {
            var culture = Culture.GetCurrent();

            SetItems(s_translationKeys.Select(key => new KeyValuePair<object, object>(
                key,
                LanguageResources.ResourceManager.GetString(key, culture))));
        }

        #endregion
    }
}
