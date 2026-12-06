// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.ViewModels;

namespace BlackSharp.HardwareMonitor.MVVM.Models
{
    /// <summary>
    /// Identifies one matching hardware-tree node and its location in the hierarchy.
    /// </summary>
    public sealed class HardwareSearchResult
    {
        #region Constructor

        /// <summary>
        /// Initializes a search result for a hardware-tree node.
        /// </summary>
        /// <param name="node">The matching node.</param>
        /// <param name="ancestors">The nodes from the hardware root to the matching node's parent.</param>
        /// <param name="context">The displayed parent path or hardware details.</param>
        /// <param name="rank">The match rank, where smaller values are closer matches.</param>
        public HardwareSearchResult(
            HardwareTreeNodeViewModel node,
            IReadOnlyList<HardwareTreeNodeViewModel> ancestors,
            string context,
            int rank)
        {
            Node      = node      ?? throw new ArgumentNullException(nameof(node));
            Ancestors = ancestors ?? throw new ArgumentNullException(nameof(ancestors));
            Name      = Node.Name;
            Context   = context   ?? string.Empty;
            Rank      = rank;
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the matching hardware-tree node.
        /// </summary>
        public HardwareTreeNodeViewModel Node { get; }

        /// <summary>
        /// Gets the nodes that must be expanded to reveal the match.
        /// </summary>
        public IReadOnlyList<HardwareTreeNodeViewModel> Ancestors { get; }

        /// <summary>
        /// Gets the displayed name of the matching node.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Gets the parent path or details displayed below the matching name.
        /// </summary>
        public string Context { get; }

        /// <summary>
        /// Gets the match rank, where smaller values are closer matches.
        /// </summary>
        public int Rank { get; }

        /// <summary>
        /// Gets whether the match required an edit to the search text.
        /// </summary>
        public bool IsSimilarMatch => Rank > 2;

        #endregion
    }
}
