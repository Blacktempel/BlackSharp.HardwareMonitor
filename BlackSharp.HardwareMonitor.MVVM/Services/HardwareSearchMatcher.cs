// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Text;
using BlackSharp.HardwareMonitor.Localization;
using System.Globalization;
using System.Text;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Matches normalized hardware-tree text with direct and typo-tolerant substring comparisons.
    /// </summary>
    internal static class HardwareSearchMatcher
    {
        #region Public

        /// <summary>
        /// Returns a match rank for a tree node's name, details, and optional ancestor phrase.
        /// </summary>
        /// <param name="query">The normalized search text.</param>
        /// <param name="name">The displayed node name.</param>
        /// <param name="detail">The displayed node details.</param>
        /// <param name="path">The names of ancestors followed by the node name.</param>
        /// <returns>A lower rank for a closer match, or <see langword="null"/> when no text matches.</returns>
        public static int? Match(string query, string name, string detail, string path)
        {
            if (string.IsNullOrEmpty(query))
            {
                return null;
            }

            var normalizedName   = Normalize(name);
            var normalizedDetail = Normalize(detail);
            var normalizedPath   = query.Contains(' ') ? Normalize(path) : string.Empty;
            var queryWithoutSymbols = RemoveSymbols(query);

            if (normalizedName == query)
            {
                return 0;
            }

            if (normalizedName.Contains(query, StringComparison.Ordinal)
             || queryWithoutSymbols.Length > 0
             && RemoveSymbols(normalizedName).Contains(queryWithoutSymbols, StringComparison.Ordinal))
            {
                return 1;
            }

            if (normalizedDetail.Contains(query, StringComparison.Ordinal)
             || normalizedPath.Contains(query, StringComparison.Ordinal)
             || queryWithoutSymbols.Length > 0
             && (RemoveSymbols(normalizedDetail).Contains(queryWithoutSymbols, StringComparison.Ordinal)
              || RemoveSymbols(normalizedPath).Contains(queryWithoutSymbols, StringComparison.Ordinal)))
            {
                return 2;
            }

            var queryCharacterCount = query.EnumerateRunes().Count();
            var maximumDistance = queryCharacterCount >= 25 ? 3
                                : queryCharacterCount >= 13 ? 2
                                : queryCharacterCount >= 5  ? 1
                                : 0;

            if (maximumDistance == 0)
            {
                return null;
            }

            var bestDistance = int.MaxValue;

            // Compare only phrases long enough to contain the query within its edit budget.
            foreach (var phrase in new[] { normalizedName, normalizedDetail, normalizedPath })
            {
                if (phrase.EnumerateRunes().Count() < queryCharacterCount - maximumDistance)
                {
                    continue;
                }

                bestDistance = Math.Min(bestDistance, LevenshteinDistance.CalculateClosestSubstring(query, phrase));

                if (bestDistance == 1)
                {
                    break;
                }
            }

            return bestDistance <= maximumDistance ? bestDistance + 2 : null;
        }

        /// <summary>
        /// Decomposes accents and applies the current culture's lowercase rules to search text.
        /// </summary>
        /// <param name="text">The text to normalize.</param>
        /// <returns>Normalized text suitable for search comparisons.</returns>
        public static string Normalize(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            var builder = new StringBuilder(text.Length);

            // Preserve letters and spacing while removing combining marks from decomposed text.
            foreach (var character in text.Normalize(NormalizationForm.FormKD))
            {
                var category = CharUnicodeInfo.GetUnicodeCategory(character);

                if (category is not (UnicodeCategory.NonSpacingMark
                    or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark))
                {
                    builder.Append(character);
                }
            }

            return builder.ToString().Trim().ToLower(Culture.GetCurrent());
        }

        #endregion

        #region Private

        /// <summary>
        /// Removes punctuation and symbols while retaining searchable letters, numbers, and spaces.
        /// </summary>
        /// <param name="text">The normalized text.</param>
        /// <returns>The text with symbols and punctuation removed.</returns>
        private static string RemoveSymbols(string text)
        {
            var builder = new StringBuilder(text.Length);

            // Copy searchable characters so labels with punctuation also match plain-text queries.
            foreach (var character in text.EnumerateRunes())
            {
                if (Rune.IsLetter(character) || Rune.IsNumber(character) || Rune.IsWhiteSpace(character))
                {
                    builder.Append(character.ToString());
                }
            }

            return builder.ToString();
        }

        #endregion
    }
}
