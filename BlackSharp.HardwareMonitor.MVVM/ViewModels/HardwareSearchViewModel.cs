// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Collections;
using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.MVVM.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Searches a hardware tree and tracks search state, ranked results and the selected node.
    /// </summary>
    public sealed class HardwareSearchViewModel : ViewModelBase
    {
        #region Constructor

        /// <summary>
        /// Initializes search commands for the hardware tree.
        /// </summary>
        public HardwareSearchViewModel()
        {
            ClearCommand             = new RelayCommand(Clear);
            CloseCommand             = new RelayCommand(Close);
            OpenCommand              = new RelayCommand(Open);
            SelectFirstResultCommand = new RelayCommand(SelectFirstResult);
            SelectResultCommand      = new RelayCommand<HardwareSearchResult>(SelectResult);
            ToggleCommand            = new RelayCommand(Toggle);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Holds the root nodes included in the search.
        /// </summary>
        private IReadOnlyList<HardwareTreeNodeViewModel> _hardware = Array.Empty<HardwareTreeNodeViewModel>();

        private bool _isOpen;

        /// <summary>
        /// Stores the search text entered by the user.
        /// </summary>
        private string _query = string.Empty;

        /// <summary>
        /// Stores the row selected in the hardware tree.
        /// </summary>
        private HardwareTreeNodeViewModel _selectedNode;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the matching nodes ordered by match quality.
        /// </summary>
        public ObservableCollectionEx<HardwareSearchResult> Results { get; } = new();

        /// <summary>
        /// Gets the command that clears the search text and requests focus on the search field.
        /// </summary>
        public IRelayCommand ClearCommand { get; }

        /// <summary>
        /// Gets the command that closes the search and clears the current query.
        /// </summary>
        public IRelayCommand CloseCommand { get; }

        /// <summary>
        /// Gets the command that opens the search and requests focus on the search field.
        /// </summary>
        public IRelayCommand OpenCommand { get; }

        /// <summary>
        /// Gets the command that selects the first available result.
        /// </summary>
        public IRelayCommand SelectFirstResultCommand { get; }

        /// <summary>
        /// Gets the command that selects a current result and requests navigation to its node.
        /// </summary>
        public IRelayCommand<HardwareSearchResult> SelectResultCommand { get; }

        /// <summary>
        /// Gets the command that opens or closes the search.
        /// </summary>
        public IRelayCommand ToggleCommand { get; }

        /// <summary>
        /// Gets whether the search is open.
        /// </summary>
        public bool IsOpen
        {
            get => _isOpen;
            private set => SetField(ref _isOpen, value);
        }

        /// <summary>
        /// Gets or sets the search text. A <see langword="null"/> value sets an empty query.
        /// </summary>
        public string Query
        {
            get => _query;
            set
            {
                if (SetField(ref _query, value ?? string.Empty))
                {
                    Refresh();
                }
            }
        }

        /// <summary>
        /// Gets or sets the selected hardware-tree node, or <see langword="null"/> for an empty selection.
        /// </summary>
        public HardwareTreeNodeViewModel SelectedNode
        {
            get => _selectedNode;
            set => SetField(ref _selectedNode, value);
        }

        /// <summary>
        /// Gets whether the user entered non-whitespace search text.
        /// </summary>
        public bool HasQuery => !string.IsNullOrWhiteSpace(Query);

        /// <summary>
        /// Gets whether a query is present and the result collection is empty.
        /// </summary>
        public bool HasNoResults => HasQuery && Results.Count == 0;

        #endregion

        #region Public

        /// <summary>
        /// Collects and ranks matches for the current query and updates the result collection.
        /// </summary>
        public void Refresh()
        {
            var query   = HardwareSearchMatcher.Normalize(Query);
            var matches = new List<HardwareSearchResult>();

            if (query.Length > 0)
            {
                var ancestors = new List<HardwareTreeNodeViewModel>();
                var visited   = new HashSet<HardwareTreeNodeViewModel>(ReferenceEqualityComparer.Instance);

                // Collect matches from each hardware root and its descendants.
                foreach (var root in _hardware)
                {
                    CollectMatches(root, ancestors, query, matches, visited);
                }
            }

            var ordered = matches
                .OrderBy(result => result.Rank)
                .ThenBy(result => result.Name, StringComparer.Create(Culture.GetCurrent(), true))
                .ToArray();

            // Compare the counts, then check each result's node, rank, name and context.
            if (Results.Count != ordered.Length
             || ordered.Where((result, index) => !ReferenceEquals(result.Node, Results[index].Node)
                    || result.Rank != Results[index].Rank
                    || result.Name != Results[index].Name
                    || result.Context != Results[index].Context).Any())
            {
                Results.Clear();

                // Add each ranked match to the result collection.
                foreach (var result in ordered)
                {
                    Results.Add(result);
                }
            }

            OnPropertyChanged(nameof(HasQuery    ));
            OnPropertyChanged(nameof(HasNoResults));
        }

        /// <summary>
        /// Replaces the search roots, clears the selected node and refreshes the matches.
        /// </summary>
        /// <param name="hardware">The new roots, or <see langword="null"/> for an empty tree.</param>
        public void SetHardware(IReadOnlyList<HardwareTreeNodeViewModel> hardware)
        {
            _hardware    = hardware ?? Array.Empty<HardwareTreeNodeViewModel>();
            SelectedNode = null;

            Refresh();
        }

        #endregion

        #region Internal

        /// <summary>
        /// Selects a node in the current tree and expands its ancestors.
        /// </summary>
        /// <param name="node">The node to select.</param>
        internal void NavigateToNode(HardwareTreeNodeViewModel node)
        {
            var ancestors = new List<HardwareTreeNodeViewModel>();

            if (TryFindAncestors(_hardware, node, ancestors))
            {
                NavigateToNode(node, ancestors);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Clears the current query and requests focus on the search field.
        /// </summary>
        private void Clear()
        {
            ClearQuery();

            FocusRequested?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Sets an empty query and raises the query-cleared event.
        /// </summary>
        private void ClearQuery()
        {
            Query = string.Empty;

            QueryCleared?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Closes the search and clears the current query.
        /// </summary>
        private void Close()
        {
            IsOpen = false;

            ClearQuery();
        }

        /// <summary>
        /// Searches the current node and its descendants and appends matching results.
        /// </summary>
        /// <param name="node">The node to search, or <see langword="null"/> for an empty branch.</param>
        /// <param name="ancestors">The path from the root to the current node's parent.</param>
        /// <param name="query">The normalized query.</param>
        /// <param name="matches">The list that receives matching results.</param>
        /// <param name="visited">The set used to track which nodes have been searched.</param>
        private static void CollectMatches(
            HardwareTreeNodeViewModel node,
            List<HardwareTreeNodeViewModel> ancestors,
            string query,
            List<HardwareSearchResult> matches,
            HashSet<HardwareTreeNodeViewModel> visited)
        {
            if (node == null || !visited.Add(node))
            {
                return;
            }

            var path = string.Join(" ", ancestors.Select(ancestor => ancestor.Name).Append(node.Name));
            var rank = HardwareSearchMatcher.Match(query, node.Name, node.Detail, path);

            if (rank.HasValue)
            {
                var context = ancestors.Count == 0
                    ? node.Detail
                    : string.Join(" › ", ancestors.Select(ancestor => ancestor.Name));

                matches.Add(new HardwareSearchResult(
                    node,
                    ancestors.ToArray(),
                    context,
                    rank.Value));
            }

            ancestors.Add(node);

            // Collect matches from each child using the path that includes the current node.
            foreach (var child in node.Children)
            {
                CollectMatches(child, ancestors, query, matches, visited);
            }

            ancestors.RemoveAt(ancestors.Count - 1);
        }

        /// <summary>
        /// Requests the hardware view, opens the search and requests focus.
        /// </summary>
        private void Open()
        {
            HardwareViewRequested?.Invoke(this, EventArgs.Empty);

            IsOpen = true;

            FocusRequested?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Selects the top-ranked match when the results contain a match.
        /// </summary>
        private void SelectFirstResult()
        {
            if (Results.Count > 0)
            {
                SelectResult(Results[0]);
            }
        }

        /// <summary>
        /// Expands a current result's ancestors, selects its node, closes the search and requests navigation.
        /// </summary>
        /// <param name="result">The current result to select, or <see langword="null"/> to keep the current search state.</param>
        private void SelectResult(HardwareSearchResult result)
        {
            if (result == null || !Results.Contains(result))
            {
                return;
            }

            NavigateToNode(result.Node, result.Ancestors);
        }

        /// <summary>
        /// Expands the supplied ancestors, selects the node and closes the search.
        /// </summary>
        /// <param name="node">The node to select.</param>
        /// <param name="ancestors">The path from the root to the node's parent.</param>
        private void NavigateToNode(HardwareTreeNodeViewModel node, IReadOnlyList<HardwareTreeNodeViewModel> ancestors)
        {
            // Expand each ancestor in the selected node's path.
            foreach (var ancestor in ancestors)
            {
                ancestor.IsExpanded = true;
            }

            SelectedNode = node;

            Close();

            NavigationRequested?.Invoke(this, node);
        }

        /// <summary>
        /// Finds the path of parents for a node by reference.
        /// </summary>
        /// <param name="nodes">The nodes to check at the current level.</param>
        /// <param name="target">The node to find.</param>
        /// <param name="ancestors">Receives the path to the target's parent when found.</param>
        /// <returns>Whether the target was found.</returns>
        private static bool TryFindAncestors(IReadOnlyList<HardwareTreeNodeViewModel> nodes,
            HardwareTreeNodeViewModel target, List<HardwareTreeNodeViewModel> ancestors)
        {
            // Check each node for the target.
            foreach (var node in nodes)
            {
                if (ReferenceEquals(node, target))
                {
                    return true;
                }

                if (node.Children.Count > 0)
                {
                    ancestors.Add(node);

                    if (TryFindAncestors(node.Children, target, ancestors))
                    {
                        return true;
                    }

                    ancestors.RemoveAt(ancestors.Count - 1);
                }
            }

            return false;
        }

        /// <summary>
        /// Opens a closed search or closes an open search.
        /// </summary>
        private void Toggle()
        {
            if (IsOpen)
            {
                Close();
            }
            else
            {
                Open();
            }
        }

        #endregion

        #region Events

        /// <summary>
        /// Occurs when opening the search requests the hardware view.
        /// </summary>
        public event EventHandler HardwareViewRequested;

        /// <summary>
        /// Requests focus on the search field.
        /// </summary>
        public event EventHandler FocusRequested;

        /// <summary>
        /// Signals that the query was cleared.
        /// </summary>
        public event EventHandler QueryCleared;

        /// <summary>
        /// Occurs when navigation selects a node in the hardware tree.
        /// </summary>
        public event EventHandler<HardwareTreeNodeViewModel> NavigationRequested;

        #endregion
    }
}
