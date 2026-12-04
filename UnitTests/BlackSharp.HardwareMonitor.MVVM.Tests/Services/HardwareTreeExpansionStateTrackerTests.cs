// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Collections;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.Services
{
    /// <summary>
    /// Verifies persisted expansion paths for synthetic connection trees.
    /// </summary>
    [TestClass]
    public sealed class HardwareTreeExpansionStateTrackerTests
    {
        #region Public

        /// <summary>
        /// Verifies that reintroduced branches restore expansion only in their original connection scope.
        /// </summary>
        [TestMethod]
        public void MissingTreePathsRestoreOnlyForTheirConnection()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory("mosaic-tree-state-test-");

            try
            {
                var path = Path.Combine(directory.FullName, "tree.json");

                var store = new HardwareTreeExpansionStateStore(path);
                var roots = new ObservableCollectionEx<HardwareTreeNodeViewModel>();

                var root  = CreateNode("device/root");
                var child = CreateNode("node/child");

                child.Children.Add(CreateNode("leaf"));

                root.Children.Add(child);
                roots.Add(root);

                // Act
                using (var tracker = new HardwareTreeExpansionStateTracker(roots, store, "first"))
                {
                    root .IsExpanded = true;
                    child.IsExpanded = true;

                    roots.Clear();
                    tracker.SaveExpansionState();
                }

                // Arrange
                var replacement = CreateNode("device/root");

                var replacementChild = CreateNode("node/child");
                replacementChild.Children.Add(CreateNode("leaf"));

                roots.Add(replacement);

                // Act
                using (var tracker = new HardwareTreeExpansionStateTracker(roots, store, "second"))
                {
                    tracker.SaveExpansionState();
                }

                // Assert
                Assert.IsFalse(replacement.IsExpanded);
                Assert.IsFalse(replacementChild.IsExpanded);

                // Act
                var reloadedStore = new HardwareTreeExpansionStateStore(path);
                using var restoredTracker = new HardwareTreeExpansionStateTracker(roots, reloadedStore, "first");

                replacement.Children.Add(replacementChild);

                // Assert
                Assert.IsTrue(replacement.IsExpanded);
                Assert.IsTrue(replacementChild.IsExpanded);

                Assert.IsEmpty(reloadedStore.LoadExpandedNodeKeys("second"));
            }
            finally
            {
                File.Delete(Path.Combine(directory.FullName, "tree.json"));
                directory.Delete();
            }
        }

        /// <summary>
        /// Checks that switching sessions saves the old session's expansion paths under its own ID.
        /// Disposing the view model saves the active session's paths under its ID.
        /// </summary>
        [TestMethod]
        public async Task MainViewModelSavesOnSessionSwitchAndDisposal()
        {
            // Arrange
            var directory = Directory.CreateTempSubdirectory("mosaic-tree-state-test-");
            var path      = Path.Combine(directory.FullName, "tree.json");

            var settings  = new HardwareMonitorSettings { InitialSetupCompleted = true };
            var services  = new SettingsWindowTestServices();

            try
            {
                using var viewModel = new MainWindowViewModel(
                    null, services, services, services, services, settings, services, services, services,
                    hardwareTreeExpansionStatePath: path);

                viewModel.AddImportedHardwareData(CreateCapture(), "first.json");
                viewModel.AddImportedHardwareData(CreateCapture(), "second.json");

                await viewModel.StartAsync();

                var first   = viewModel.Sessions[0];
                var second  = viewModel.Sessions[1];
                var store   = new HardwareTreeExpansionStateStore(path);

                // Act
                first.Hardware.Single().IsExpanded = true;
                viewModel.SelectedSession = second;

                // Assert
                Assert.IsFalse(second.Hardware.Single().IsExpanded);

                Assert.HasCount(1, store.LoadExpandedNodeKeys(first.ID));

                Assert.IsEmpty(store.LoadExpandedNodeKeys(second.ID));

                // Act
                second.Hardware.Single().IsExpanded = true;
                viewModel.Dispose();

                // Assert
                Assert.HasCount(1, store.LoadExpandedNodeKeys(first.ID));
                Assert.HasCount(1, store.LoadExpandedNodeKeys(second.ID));
            }
            finally
            {
                File.Delete(path);
                directory.Delete();
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a capture containing an expandable hardware branch.
        /// </summary>
        /// <returns>An imported snapshot with a unique capture identifier.</returns>
        private static HardwareMonitorDataFile CreateCapture()
        {
            return new HardwareMonitorDataFile
            {
                CaptureID = Guid.NewGuid().ToString("D"),
                Snapshot  = new HardwareMonitorSnapshot
                {
                    Hardware = new[]
                    {
                        new HardwareModel
                        {
                            HardwareID  = "device/root",
                            Name        = "Device",
                            SubHardware = new[]
                            {
                                new HardwareModel { HardwareID = "node/child", Name = "Child" },
                            },
                        },
                    },
                },
            };
        }

        /// <summary>
        /// Creates a synthetic hardware node with the supplied identifier and a test client.
        /// </summary>
        /// <param name="hardwareID">The hardware identifier used in the path.</param>
        /// <returns>The projected hardware node.</returns>
        private static HardwareTreeNodeViewModel CreateNode(string hardwareID)
        {
            var hardware = new HardwareModel { HardwareID = hardwareID, Name = hardwareID };

            return HardwareTreeNodeViewModel.CreateHardwareNode(hardware, new TestHardwareMonitorClient(), TemperatureUnit.Celsius);
        }

        #endregion
    }
}
