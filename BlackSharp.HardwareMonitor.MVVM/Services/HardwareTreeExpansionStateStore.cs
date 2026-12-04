// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using System.Text.Json;

namespace BlackSharp.HardwareMonitor.MVVM.Services
{
    /// <summary>
    /// Persists expanded hardware-tree paths for each connection scope.
    /// </summary>
    internal sealed class HardwareTreeExpansionStateStore
    {
        #region Constructor

        /// <summary>
        /// Initializes the store for a hardware-tree state file.
        /// </summary>
        /// <param name="statePath">The path of the JSON state file.</param>
        /// <exception cref="ArgumentException">Thrown when <paramref name="statePath"/> is invalid.</exception>
        public HardwareTreeExpansionStateStore(string statePath)
        {
            _statePath = string.IsNullOrWhiteSpace(statePath)
                ? throw new ArgumentException("State path is required.", nameof(statePath))
                : Path.GetFullPath(statePath);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Identifies the stable-ID path format used by the state file.
        /// </summary>
        private const int CurrentSchemaVersion = 1;

        /// <summary>
        /// Separates escaped hardware-tree path segments.
        /// </summary>
        private const string PathSeparator = "/";

        /// <summary>
        /// Enables indentation in the serialized JSON.
        /// </summary>
        private static readonly JsonSerializerOptions s_jsonSerializerOptions =
            new()
            {
                WriteIndented = true,
            };

        /// <summary>
        /// Stores the absolute path of the JSON state file.
        /// </summary>
        private readonly string _statePath;

        #endregion

        #region Public

        /// <summary>
        /// Saves the tree's expanded paths and retained paths for the supplied connection scope.
        /// </summary>
        /// <param name="scopeID">The connection identifier. A blank value selects the default scope.</param>
        /// <param name="roots">The current hardware-tree roots.</param>
        /// <param name="retainedNodeKeys">Previously retained expanded paths to include.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="roots"/> or <paramref name="retainedNodeKeys"/> is <see langword="null"/>.
        /// </exception>
        public void Save(string scopeID, IEnumerable<HardwareTreeNodeViewModel> roots, IEnumerable<string> retainedNodeKeys)
        {
            ArgumentNullException.ThrowIfNull(roots);
            ArgumentNullException.ThrowIfNull(retainedNodeKeys);

            var expandedNodeKeys = new List<string>();

            CollectExpandedNodeKeys(roots, new List<string>(), expandedNodeKeys);

            expandedNodeKeys.AddRange(retainedNodeKeys);

            try
            {
                var directory = Path.GetDirectoryName(_statePath);

                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var state = LoadState();
                var scope = string.IsNullOrWhiteSpace(scopeID) ? "default" : scopeID;

                state.Scopes ??= new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

                state.Scopes[scope] = expandedNodeKeys
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(value => value, StringComparer.Ordinal)
                    .ToArray();

                var json = JsonSerializer.Serialize(state, s_jsonSerializerOptions);

                File.WriteAllText(_statePath, json);
            }
            catch
            {
                // Ignore errors that prevent saving the expansion state.
            }
        }

        /// <summary>
        /// Loads expanded paths for the supplied connection scope.
        /// </summary>
        /// <param name="scopeID">The connection identifier. A blank value selects the default scope.</param>
        /// <returns>The saved escaped paths for the scope, or an empty set if none are stored.</returns>
        public HashSet<string> LoadExpandedNodeKeys(string scopeID)
        {
            var state = LoadState();
            var scope = string.IsNullOrWhiteSpace(scopeID) ? "default" : scopeID;

            state.Scopes ??= new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

            if (state.Scopes.TryGetValue(scope, out var scopedKeys))
            {
                return new HashSet<string>(scopedKeys ?? Array.Empty<string>(), StringComparer.Ordinal);
            }

            return new HashSet<string>(StringComparer.Ordinal);
        }

        #endregion

        #region Private

        /// <summary>
        /// Collects expanded paths recursively from the current hardware tree.
        /// </summary>
        /// <param name="nodes">The nodes at the current tree depth.</param>
        /// <param name="pathSegments">The path from the roots to the current depth.</param>
        /// <param name="expandedNodeKeys">Receives expanded escaped paths.</param>
        private static void CollectExpandedNodeKeys(
            IEnumerable<HardwareTreeNodeViewModel> nodes,
            List<string> pathSegments,
            List<string> expandedNodeKeys)
        {
            // Record each expanded branch's path and recurse into each node's children.
            foreach (var node in nodes)
            {
                pathSegments.Add(node.TreeStateKeySegment);

                if (node.IsExpanded && node.Children.Count > 0)
                {
                    expandedNodeKeys.Add(CreatePathKey(pathSegments));
                }

                if (node.Children.Count > 0)
                {
                    CollectExpandedNodeKeys(node.Children, pathSegments, expandedNodeKeys);
                }

                pathSegments.RemoveAt(pathSegments.Count - 1);
            }
        }

        /// <summary>
        /// Escapes and joins hardware-tree identity segments into a stable path key.
        /// </summary>
        /// <param name="pathSegments">The identity segments from root to node.</param>
        /// <returns>The escaped path key.</returns>
        private static string CreatePathKey(IEnumerable<string> pathSegments)
        {
            return string.Join(PathSeparator, pathSegments.Select(segment => Uri.EscapeDataString(segment ?? string.Empty)));
        }

        /// <summary>
        /// Reads the persisted expansion state from the JSON file.
        /// </summary>
        /// <returns>The stored state for the current schema, or an empty state if loading fails or the schema differs.</returns>
        private HardwareTreeExpansionState LoadState()
        {
            try
            {
                if (!File.Exists(_statePath))
                {
                    return new HardwareTreeExpansionState();
                }

                var json = File.ReadAllText(_statePath);
                var state = JsonSerializer.Deserialize<HardwareTreeExpansionState>(json, s_jsonSerializerOptions);

                return state?.SchemaVersion == CurrentSchemaVersion ? state : new HardwareTreeExpansionState();
            }
            catch
            {
                return new HardwareTreeExpansionState();
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Contains connection-scoped expansion paths from the state file.
        /// </summary>
        private sealed class HardwareTreeExpansionState
        {
            #region Properties

            /// <summary>
            /// Gets or sets the state-file format version.
            /// </summary>
            public int SchemaVersion { get; set; } = CurrentSchemaVersion;

            /// <summary>
            /// Gets or sets expansion paths keyed by connection scope.
            /// </summary>
            public Dictionary<string, string[]> Scopes { get; set; } = new(StringComparer.OrdinalIgnoreCase);

            #endregion
        }

        #endregion
    }
}
