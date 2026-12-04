// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Collections;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using System.Collections.Specialized;
using System.ComponentModel;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Retains expanded hardware paths for a connection's observed tree.
    /// </summary>
    internal sealed class HardwareTreeExpansionStateTracker : IDisposable
    {
        #region Constructor

        /// <summary>
        /// Loads the saved expansion paths and observes the hardware tree for topology and expansion changes.
        /// </summary>
        /// <param name="hardware">The root hardware collection to track.</param>
        /// <param name="expansionStateStore">The store for the connection's expansion paths.</param>
        /// <param name="scopeID">The connection identifier. A blank value selects the store's default scope.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="hardware"/> or <paramref name="expansionStateStore"/> is <see langword="null"/>.
        /// </exception>
        public HardwareTreeExpansionStateTracker(
            ObservableCollectionEx<HardwareTreeNodeViewModel> hardware,
            HardwareTreeExpansionStateStore expansionStateStore,
            string scopeID)
        {
            ArgumentNullException.ThrowIfNull(hardware);
            ArgumentNullException.ThrowIfNull(expansionStateStore);

            _hardware            = hardware;
            _expansionStateStore = expansionStateStore;
            _scopeID             = scopeID;
            _expandedNodeKeys    = expansionStateStore.LoadExpandedNodeKeys(scopeID);

            ObserveCollection(hardware, string.Empty, null);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Contains the store for the connection's expansion paths.
        /// </summary>
        private readonly HardwareTreeExpansionStateStore _expansionStateStore;

        /// <summary>
        /// Contains the connection identifier for the persisted paths.
        /// </summary>
        private readonly string _scopeID;

        /// <summary>
        /// Contains the root hardware nodes being observed.
        /// </summary>
        private readonly ObservableCollectionEx<HardwareTreeNodeViewModel> _hardware;

        /// <summary>
        /// Contains saved and observed expansion paths, including paths for nodes absent from the tree.
        /// </summary>
        private readonly HashSet<string> _expandedNodeKeys;

        /// <summary>
        /// Maps the root and child collections to their observed members and owners.
        /// </summary>
        private readonly Dictionary<ObservableCollectionEx<HardwareTreeNodeViewModel>, CollectionObservation>
            _observedCollections = new(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// Maps observed nodes to their escaped tree paths.
        /// </summary>
        private readonly Dictionary<HardwareTreeNodeViewModel, string> _observedNodeKeys =
            new(ReferenceEqualityComparer.Instance);

        /// <summary>
        /// Indicates that the tracker is disposed.
        /// </summary>
        private bool _disposed;

        #endregion

        #region Public

        /// <summary>
        /// Marks the tracker disposed and detaches its collection and node subscriptions.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            if (_observedCollections.ContainsKey(_hardware))
            {
                UnobserveCollection(_hardware);
            }
        }

        /// <summary>
        /// Saves expanded paths from the current tree together with retained paths.
        /// </summary>
        public void SaveExpansionState() => _expansionStateStore.Save(_scopeID, _hardware, _expandedNodeKeys);

        #endregion

        #region Private

        /// <summary>
        /// Appends an escaped node segment to its parent path.
        /// </summary>
        /// <param name="parentKey">The parent node's escaped path.</param>
        /// <param name="node">The node contributing the next path segment.</param>
        /// <returns>The node's escaped path key.</returns>
        private static string CreatePathKey(string parentKey, HardwareTreeNodeViewModel node)
        {
            var segment = Uri.EscapeDataString(node.TreeStateKeySegment ?? string.Empty);

            return string.IsNullOrEmpty(parentKey) ? segment : parentKey + "/" + segment;
        }

        /// <summary>
        /// Subscribes to a hardware collection and tracks its existing nodes.
        /// </summary>
        /// <param name="collection">The collection to observe.</param>
        /// <param name="parentKey">The escaped path of the owning node, or an empty string for roots.</param>
        /// <param name="owner">The node owning the collection, or <see langword="null"/> for roots.</param>
        private void ObserveCollection(
            ObservableCollectionEx<HardwareTreeNodeViewModel> collection,
            string parentKey,
            HardwareTreeNodeViewModel owner)
        {
            var observation = new CollectionObservation(parentKey, owner);

            _observedCollections.Add(collection, observation);

            collection.CollectionChanged += OnTreeCollectionChanged;

            // Record each existing node and subscribe to its expansion state and child collection.
            foreach (var node in collection)
            {
                observation.Nodes.Add(node);

                ObserveNode(node, parentKey);
            }
        }

        /// <summary>
        /// Tracks a node's expansion state and recursively observes its children.
        /// </summary>
        /// <param name="node">The hardware node to observe.</param>
        /// <param name="parentKey">The escaped path of the node's parent.</param>
        private void ObserveNode(HardwareTreeNodeViewModel node, string parentKey)
        {
            var pathKey = CreatePathKey(parentKey, node);

            _observedNodeKeys.Add(node, pathKey);

            node.PropertyChanged += OnNodePropertyChanged;

            if (node.IsExpanded)
            {
                _expandedNodeKeys.Add(pathKey);
            }
            else if (_expandedNodeKeys.Contains(pathKey) && node.Children.Count > 0)
            {
                node.IsExpanded = true;
            }

            ObserveCollection(node.Children, pathKey, node);
        }

        /// <summary>
        /// Updates retained paths when a tracked node expands or collapses.
        /// </summary>
        /// <param name="sender">The node that raised the notification.</param>
        /// <param name="e">The changed property.</param>
        private void OnNodePropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (_disposed || e.PropertyName != nameof(HardwareTreeNodeViewModel.IsExpanded)
             || sender is not HardwareTreeNodeViewModel node
             || !_observedNodeKeys.TryGetValue(node, out var pathKey))
            {
                return;
            }

            if (node.IsExpanded)
            {
                _expandedNodeKeys.Add(pathKey);
            }
            else if (node.Children.Count > 0)
            {
                // Remove the retained path for a collapsed node with children.
                _expandedNodeKeys.Remove(pathKey);
            }
        }

        /// <summary>
        /// Updates the changed collection's node subscriptions and applies retained expansion to its populated owner.
        /// </summary>
        /// <param name="sender">The changed hardware collection.</param>
        /// <param name="e">The collection change.</param>
        private void OnTreeCollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (_disposed || sender is not ObservableCollectionEx<HardwareTreeNodeViewModel> collection
             || !_observedCollections.TryGetValue(collection, out var observation)
             || e.Action == NotifyCollectionChangedAction.Move)
            {
                return;
            }

            var currentNodes = new HashSet<HardwareTreeNodeViewModel>(collection, ReferenceEqualityComparer.Instance);

            // Unsubscribe each previously observed node absent from the changed collection.
            foreach (var node in observation.Nodes)
            {
                if (!currentNodes.Contains(node))
                {
                    UnobserveNode(node);
                }
            }

            // Subscribe to each newly observed member of this collection.
            foreach (var node in currentNodes)
            {
                if (!observation.Nodes.Contains(node))
                {
                    ObserveNode(node, observation.ParentKey);
                }
            }

            observation.Nodes = currentNodes;

            if (observation.Owner is { } owner && owner.Children.Count > 0
             && _expandedNodeKeys.Contains(observation.ParentKey) && !owner.IsExpanded)
            {
                owner.IsExpanded = true;
            }
        }

        /// <summary>
        /// Detaches a collection's notification handler and its recorded nodes' subscriptions.
        /// </summary>
        /// <param name="collection">The collection to stop observing.</param>
        private void UnobserveCollection(ObservableCollectionEx<HardwareTreeNodeViewModel> collection)
        {
            if (!_observedCollections.Remove(collection, out var observation))
            {
                return;
            }

            collection.CollectionChanged -= OnTreeCollectionChanged;

            // Detach the property and child-collection subscriptions of each recorded member.
            foreach (var node in observation.Nodes)
            {
                UnobserveNode(node);
            }
        }

        /// <summary>
        /// Releases a node subscription and its child collection subscriptions.
        /// </summary>
        /// <param name="node">The node to stop observing.</param>
        private void UnobserveNode(HardwareTreeNodeViewModel node)
        {
            node.PropertyChanged -= OnNodePropertyChanged;

            _observedNodeKeys.Remove(node);

            UnobserveCollection(node.Children);
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Records the parent path, owner and current nodes of an observed collection.
        /// </summary>
        private sealed class CollectionObservation
        {
            #region Constructor

            /// <summary>
            /// Initializes an observation with a parent path and owning node.
            /// </summary>
            /// <param name="parentKey">The escaped path of the owning node, or an empty string for roots.</param>
            /// <param name="owner">The owning node, or <see langword="null"/> for roots.</param>
            public CollectionObservation(string parentKey, HardwareTreeNodeViewModel owner)
            {
                ParentKey = parentKey;
                Owner     = owner;
            }

            #endregion

            #region Properties

            /// <summary>
            /// Gets the escaped path of the owning node, or an empty string for roots.
            /// </summary>
            public string ParentKey { get; }

            /// <summary>
            /// Gets the node owning the collection, or <see langword="null"/> for roots.
            /// </summary>
            public HardwareTreeNodeViewModel Owner { get; }

            /// <summary>
            /// Gets or sets the collection members currently subscribed to by the tracker.
            /// </summary>
            public HashSet<HardwareTreeNodeViewModel> Nodes { get; set; } =
                new(ReferenceEqualityComparer.Instance);

            #endregion
        }

        #endregion
    }
}
