// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitor.MVVM.Tests.ViewModels
{
    /// <summary>
    /// Verifies hardware search results and navigation state.
    /// </summary>
    [TestClass]
    public sealed class HardwareSearchViewModelTests
    {
        #region Public

        /// <summary>
        /// Checks that selecting a search result reveals the sensor in the tree and clears the query.
        /// The selection also raises a navigation request.
        /// </summary>
        [TestMethod]
        public void SelectResultExpandsAncestorsAndClearsQuery()
        {
            // Arrange
            var root = CreateHardware("memory", "System Memory", "sensor-1", "Memory Load");

            var search = new HardwareSearchViewModel();
            search.SetHardware([root]);
            search.Query = "memroy load";

            var result = search.Results.Single(item => item.Name == "Memory Load");

            HardwareTreeNodeViewModel selected = null;
            search.NavigationRequested += (_, item) => selected = item;

            // Act
            search.SelectResultCommand.Execute(result);

            // Assert
            Assert.AreSame(result.Node, selected);
            Assert.AreSame(result.Node, search.SelectedNode);

            Assert.IsTrue(result.Ancestors.All(node => node.IsExpanded));

            Assert.AreEqual(string.Empty, search.Query);

            Assert.IsFalse(search.HasQuery);
        }

        /// <summary>
        /// Verifies that replacing the search roots clears the selection and refreshes the results for the query.
        /// </summary>
        [TestMethod]
        public void SetHardwareReplacesResultsAndSelection()
        {
            // Arrange
            var first  = CreateHardware("memory" , "System Memory", "sensor-1", "Memory Load"      );
            var second = CreateHardware("storage", "Storage"      , "sensor-2", "Drive Temperature");

            var search = new HardwareSearchViewModel();
            search.SetHardware([first]);
            search.Query = "memory";
            search.SelectedNode = first;

            // Act
            search.SetHardware([second]);

            // Assert
            Assert.AreEqual(0, search.Results.Count);

            Assert.IsTrue(search.HasNoResults);

            Assert.IsNull(search.SelectedNode);
        }

        /// <summary>
        /// Verifies that clearing the search leaves the hardware selection in place.
        /// </summary>
        [TestMethod]
        public void ClearSearchKeepsSelectedNode()
        {
            // Arrange
            var root = CreateHardware("memory", "System Memory", "sensor-1", "Memory Load");

            var search = new HardwareSearchViewModel();
            search.SetHardware([root]);
            search.Query = "memory";
            search.SelectedNode = root;

            // Act
            search.ClearCommand.Execute(null);

            // Assert
            Assert.AreEqual(string.Empty, search.Query);

            Assert.AreSame(root, search.SelectedNode);

            Assert.AreEqual(0, search.Results.Count);
        }

        /// <summary>
        /// Verifies that a misspelled query yields a similar match and an exact query yields a direct match.
        /// </summary>
        [TestMethod]
        public void ResultsIdentifySimilarMatches()
        {
            // Arrange
            var root = CreateHardware("memory", "System Memory", "sensor-1", "Memory Load");

            var search = new HardwareSearchViewModel();
            search.SetHardware([root]);

            // Act
            search.Query = "memory";
            var directMatch = search.Results.Single(item => item.Name == "System Memory");

            search.Query = "memroy";
            var similarMatch = search.Results.Single(item => item.Name == "System Memory");

            // Assert
            Assert.IsFalse(directMatch.IsSimilarMatch);
            Assert.IsTrue(similarMatch.IsSimilarMatch);
        }

        /// <summary>
        /// Checks that every open command requests the hardware view and keyboard focus.
        /// </summary>
        [TestMethod]
        public void OpenRequestsHardwareAndFocusOnEveryInvocation()
        {
            // Arrange
            int hardwareRequests = 0;
            int focusRequests    = 0;

            var search = new HardwareSearchViewModel();

            search.HardwareViewRequested += (_, _) => hardwareRequests++;
            search.FocusRequested += (_, _) => focusRequests++;

            // Act
            search.OpenCommand.Execute(null);
            search.Query = "memory";
            search.OpenCommand.Execute(null);

            // Assert
            Assert.IsTrue(search.IsOpen);

            Assert.AreEqual("memory", search.Query);
            Assert.AreEqual(2, hardwareRequests);
            Assert.AreEqual(2, focusRequests);
        }

        /// <summary>
        /// Checks that closing search clears the query and results but preserves the selected tree node.
        /// </summary>
        [TestMethod]
        public void ToggleClosesAndClearsResults()
        {
            // Arrange
            var root   = CreateHardware("memory", "System Memory", "sensor-1", "Memory Load");
            var search = new HardwareSearchViewModel();

            search.SetHardware([root]);
            search.SelectedNode = root;

            int queryResets   = 0;
            int focusRequests = 0;

            search.QueryCleared   += (_, _) => queryResets++;
            search.FocusRequested += (_, _) => focusRequests++;

            // Act
            search.ToggleCommand.Execute(null);
            search.Query = "memory";
            search.ToggleCommand.Execute(null);

            // Assert
            Assert.IsFalse(search.IsOpen);

            Assert.AreEqual(string.Empty, search.Query);
            Assert.AreEqual(0, search.Results.Count);

            Assert.AreSame(root, search.SelectedNode);

            Assert.AreEqual(1, queryResets);
            Assert.AreEqual(1, focusRequests);
        }

        /// <summary>
        /// Checks that clearing an empty query resets the search field and requests focus, leaving search open.
        /// </summary>
        [TestMethod]
        public void ClearRequestsResetAndFocusWithEmptyQuery()
        {
            // Arrange
            var search = new HardwareSearchViewModel();
            search.OpenCommand.Execute(null);

            int queryResets   = 0;
            int focusRequests = 0;

            search.QueryCleared   += (_, _) => queryResets++;
            search.FocusRequested += (_, _) => focusRequests++;

            // Act
            search.ClearCommand.Execute(null);

            // Assert
            Assert.IsTrue(search.IsOpen);

            Assert.AreEqual(string.Empty, search.Query);
            Assert.AreEqual(1, queryResets);
            Assert.AreEqual(1, focusRequests);
        }

        /// <summary>
        /// Verifies that the first-result command selects the first match, clears the query and closes the search.
        /// </summary>
        [TestMethod]
        public void SelectFirstResultNavigatesAndClosesSearch()
        {
            // Arrange
            var root   = CreateHardware("memory", "System Memory", "sensor-1", "Memory Load");
            var search = new HardwareSearchViewModel();

            search.SetHardware([root]);
            search.OpenCommand.Execute(null);
            search.Query = "memory load";

            var firstResult = search.Results[0];
            HardwareTreeNodeViewModel selected = null;

            search.NavigationRequested += (_, result) => selected = result;

            // Act
            search.SelectFirstResultCommand.Execute(null);

            // Assert
            Assert.AreSame(firstResult.Node, selected);
            Assert.AreSame(firstResult.Node, search.SelectedNode);

            Assert.IsFalse(search.IsOpen);

            Assert.AreEqual(string.Empty, search.Query);
        }

        /// <summary>
        /// Checks that a result from the previous hardware tree is ignored.
        /// Search retains its current query and stays open, with no node selected.
        /// </summary>
        [TestMethod]
        public void SelectResultIgnoresPreviousHardware()
        {
            // Arrange
            var first  = CreateHardware("memory" , "System Memory", "sensor-1", "Memory Load"      );
            var second = CreateHardware("storage", "Storage"      , "sensor-2", "Drive Temperature");
            var search = new HardwareSearchViewModel();

            search.SetHardware([first]);
            search.OpenCommand.Execute(null);
            search.Query = "memory";

            var previousResult = search.Results[0];
            search.SetHardware([second]);

            // Act
            search.SelectResultCommand.Execute(previousResult);

            // Assert
            Assert.IsNull(search.SelectedNode);

            Assert.IsTrue(search.IsOpen);

            Assert.AreEqual("memory", search.Query);
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates one hardware root containing a named sensor.
        /// </summary>
        /// <param name="hardwareID">The hardware identifier.</param>
        /// <param name="hardwareName">The hardware name.</param>
        /// <param name="sensorID">The sensor identifier.</param>
        /// <param name="sensorName">The sensor name.</param>
        /// <returns>The hardware-tree root.</returns>
        private static HardwareTreeNodeViewModel CreateHardware(
            string hardwareID,
            string hardwareName,
            string sensorID,
            string sensorName)
        {
            return HardwareTreeNodeViewModel.CreateHardwareNode(
                new HardwareModel
                {
                    HardwareID = hardwareID,
                    Name       = hardwareName,
                    Sensors    =
                    [
                        new SensorModel
                        {
                            SensorID   = sensorID,
                            Name       = sensorName,
                            SensorKind = SensorKind.Load,
                        },
                    ],
                },
                new TestHardwareMonitorClient(),
                TemperatureUnit.Celsius);
        }

        #endregion
    }
}
