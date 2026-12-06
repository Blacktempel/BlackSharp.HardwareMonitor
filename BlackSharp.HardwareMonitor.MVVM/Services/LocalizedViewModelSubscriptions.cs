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
        /// Stores subscribed view models as weak keys.
        /// </summary>
        private static readonly ConditionalWeakTable<ILocalizedViewModel, Subscription> s_viewModels = new();

        #endregion

        #region Public

        /// <summary>
        /// Registers one localized view model to refresh on a culture change.
        /// </summary>
        /// <param name="viewModel">The view model to refresh.</param>
        public static void Register(ILocalizedViewModel viewModel) => s_viewModels.Add(viewModel, new Subscription());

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
                registration.Value.Refresh(registration.Key);
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Dispatches a view model's localization refresh to its synchronization context.
        /// </summary>
        private sealed class Subscription
        {
            #region Fields

            /// <summary>
            /// Stores the synchronization context captured when the view model registers.
            /// </summary>
            private readonly SynchronizationContext _context = SynchronizationContext.Current;

            /// <summary>
            /// Identifies the thread that registered the view model.
            /// </summary>
            private readonly int _threadID = Environment.CurrentManagedThreadId;

            #endregion

            #region Internal

            /// <summary>
            /// Requests a refresh on the view model's owning thread.
            /// </summary>
            /// <param name="viewModel">The registered view model.</param>
            internal void Refresh(ILocalizedViewModel viewModel)
            {
                if (_context == null || _threadID == Environment.CurrentManagedThreadId)
                {
                    RefreshIfRegistered(viewModel);
                }
                else
                {
                    _context.Post(state => RefreshIfRegistered((ILocalizedViewModel)state), viewModel);
                }
            }

            #endregion

            #region Private

            /// <summary>
            /// Refreshes the view model if this subscription is current.
            /// </summary>
            /// <param name="viewModel">The view model awaiting a refresh.</param>
            private void RefreshIfRegistered(ILocalizedViewModel viewModel)
            {
                if (s_viewModels.TryGetValue(viewModel, out var current) && ReferenceEquals(current, this))
                {
                    viewModel.RefreshLocalization();
                }
            }

            #endregion
        }

        #endregion
    }
}
