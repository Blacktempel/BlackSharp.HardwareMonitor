// SPDX-License-Identifier: MPL-2.0

using BlackSharp.MVVM.Models;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Refreshes translated choices with a fixed set of values.
    /// </summary>
    internal static class LocalizedChoices
    {
        #region Public

        /// <summary>
        /// Replaces each choice with its translated counterpart. Retains the enabled flags.
        /// </summary>
        /// <typeparam name="T">The choice value type.</typeparam>
        /// <param name="choices">The current choices in their display order.</param>
        /// <param name="selected">The selected choice, or <see langword="null"/>.</param>
        /// <param name="translations">The translated choices in the same order.</param>
        /// <returns>The choice for the previous selection, or <see langword="null"/>.</returns>
        public static SelectionItem<T> Refresh<T>(
            IList<SelectionItem<T>> choices,
            SelectionItem<T> selected,
            IReadOnlyList<SelectionItem<T>> translations)
            where T : struct, Enum
        {
            SelectionItem<T> result = null;

            // Replace each entry at its existing index and map the old selection to the replacement.
            for (int index = 0; index < choices.Count; ++index)
            {
                var previous = choices[index];
                var updated  = translations[index];

                updated.IsEnabled = previous.IsEnabled;
                choices[index]    = updated;

                if (ReferenceEquals(previous, selected))
                {
                    result = updated;
                }
            }

            return result;
        }

        #endregion
    }
}
