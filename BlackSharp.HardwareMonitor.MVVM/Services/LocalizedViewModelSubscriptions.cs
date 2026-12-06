// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Localization;
using System.Runtime.CompilerServices;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Notifies live view models when the application culture changes.
    /// </summary>
    internal static class LocalizedViewModelSubscriptions
    {
        #region Constructor

        /// <summary>
        /// Subscribes to application culture changes.
        /// </summary>
        static LocalizedViewModelSubscriptions()
        {
            Culture.Changed += OnCultureChanged;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Represents the presence of a view model in the subscription table.
        /// </summary>
        private static readonly object s_registered = new();

        /// <summary>
        /// Stores subscribed view models as weak keys.
        /// </summary>
        private static readonly ConditionalWeakTable<ILocalizedViewModel, object> s_viewModels = new();

        #endregion

        #region Public

        /// <summary>
        /// Registers one localized view model to refresh on a culture change.
        /// </summary>
        /// <param name="viewModel">The view model to refresh.</param>
        public static void Register(ILocalizedViewModel viewModel) => s_viewModels.Add(viewModel, s_registered);

        /// <summary>
        /// Removes a view model's subscription.
        /// </summary>
        /// <param name="viewModel">The view model to remove.</param>
        public static void Unregister(ILocalizedViewModel viewModel) => s_viewModels.Remove(viewModel);

        #endregion

        #region Private

        /// <summary>
        /// Refreshes the localized state of each registered live view model.
        /// </summary>
        /// <param name="sender">The culture change event sender.</param>
        /// <param name="e">The culture change event arguments.</param>
        private static void OnCultureChanged(object sender, EventArgs e)
        {
            // Refresh localized state for each live view model in the weak table.
            foreach (var registration in s_viewModels)
            {
                registration.Key.RefreshLocalization();
            }
        }

        #endregion
    }
}
