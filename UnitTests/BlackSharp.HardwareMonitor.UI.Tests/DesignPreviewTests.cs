// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Controls;
using BlackSharp.HardwareMonitor.UI.MockData;
using BlackSharp.HardwareMonitor.UI.Views;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies that representative designer data appears in the actual offscreen views.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class DesignPreviewTests
    {
        #region Public

        /// <summary>
        /// Verifies that the connection preview shows the remote endpoint. The simulated service accepts a connection test.
        /// </summary>
        [TestMethod]
        public async Task ConnectionPreviewShowsRemoteEndpointAndSuccessfulProbe()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(async () =>
            {
                // Arrange
                var view = new ConnectionWindow { DataContext = HardwareMonitorDesignData.ConnectionWindow };

                try
                {
                    view.Show();
                    Dispatcher.UIThread.RunJobs();

                    var host = view.GetVisualDescendants().OfType<TextBox>().Single(control =>
                        Equals(ToolTip.GetTip(control), LanguageResources.ConnectionHostToolTip));
                    var port = view.GetVisualDescendants().OfType<NumericUpDown>().Single(control =>
                        Equals(ToolTip.GetTip(control), LanguageResources.ConnectionPortToolTip));
                    var test = view.GetVisualDescendants().OfType<Button>().Single(button =>
                        Equals(button.Content, LanguageResources.TestConnectionHeader));

                    Assert.AreEqual("192.168.1.42", host.Text);
                    Assert.AreEqual((decimal)HardwareMonitorProtocolDefaults.Port, port.Value);
                    Assert.IsTrue(test.IsEffectivelyEnabled);

                    // Act
                    Click(view, test);
                    await ((ConnectionWindowViewModel)view.DataContext).TestConnectionCommand.ExecutionTask;
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(view.GetVisualDescendants().OfType<TextBlock>().Any(text =>
                        text.Text == LanguageResources.ConnectionTestSucceeded && text.IsEffectivelyVisible));
                }
                finally
                {
                    view.Close();
                }

                return true;
            }, CancellationToken.None);
        }

        /// <summary>
        /// Checks that the update preview distinguishes the available, downloading, current, and failed states.
        /// </summary>
        [TestMethod]
        public async Task RemoteUpdatePreviewShowsProgressAndEligibilityForEachTarget()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var model = HardwareMonitorDesignData.RemoteUpdateWindow;
                var view  = new RemoteUpdateWindow { DataContext = model };

                try
                {
                    // Act
                    view.Show();
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    var checkBoxes = view.GetVisualDescendants().OfType<CheckBox>().ToArray();
                    var available  = checkBoxes.Single(control => ReferenceEquals(control.DataContext, model.Targets[0]));
                    var current    = checkBoxes.Single(control => ReferenceEquals(control.DataContext, model.Targets[2]));
                    var failed     = checkBoxes.Single(control => ReferenceEquals(control.DataContext, model.Targets[3]));
                    var download   = view.GetVisualDescendants().OfType<ProgressBar>().Single(control =>
                        ReferenceEquals(control.DataContext, model.Targets[1]));

                    Assert.IsTrue(available.IsEffectivelyEnabled);
                    Assert.IsFalse(current.IsEffectivelyEnabled);
                    Assert.IsFalse(failed.IsEffectivelyEnabled);
                    Assert.AreEqual(68, download.Value);
                    Assert.IsTrue(view.GetVisualDescendants().OfType<TextBlock>().Any(text =>
                        text.Text == "The remote service is currently unreachable."));
                }
                finally
                {
                    view.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies example sensor warning rules are shown as editable upper and lower thresholds.
        /// </summary>
        [TestMethod]
        public async Task SensorWarningPreviewShowsBothEditableThresholds()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var preview = HardwareMonitorDesignData.MainWindow;
                var originalSession = preview.SelectedSession;
                var offlineSession = preview.Sessions.Single(item => item.DisplayName == "Windows Test");
                preview.SelectedSession = offlineSession;
                SensorWarningWindow view = null;

                try
                {
                    // Act
                    view = new SensorWarningWindow { DataContext = HardwareMonitorDesignData.SensorWarningWindow };
                    view.Show();
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    StringAssert.Contains(view.Title, "CPU Package");
                    Assert.AreSame(offlineSession, preview.SelectedSession);

                    var thresholds = view.GetVisualDescendants().OfType<NumericUpDown>().ToArray();
                    CollectionAssert.AreEquivalent(new decimal?[] { 30m, 75m }, thresholds.Select(control => control.Value).ToArray());
                    Assert.IsTrue(thresholds.All(control => control.IsEffectivelyEnabled));

                    var add = view.GetVisualDescendants().OfType<Button>().Single(control =>
                        AutomationProperties.GetName(control) == LanguageResources.SensorWarningAddHeader);
                    Assert.IsTrue(add.IsEffectivelyEnabled);
                }
                finally
                {
                    view?.Close();
                    preview.SelectedSession = originalSession;
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies the example display renders two hardware groups with current values and recent history.
        /// </summary>
        [TestMethod]
        public async Task OnScreenDisplayPreviewShowsSensorReadingsAndHistory()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                var view = new OnScreenDisplayWindow { DataContext = HardwareMonitorDesignData.OnScreenDisplay };

                try
                {
                    // Act
                    view.Show();
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    var values = view.GetVisualDescendants().OfType<TextBlock>().Select(text => text.Text).ToArray();
                    CollectionAssert.IsSubsetOf(new[] { "Example processor", "Example power supply", "63 °C", "42 %", "12.08 V" }, values);

                    var graphs = view.GetVisualDescendants().OfType<OnScreenDisplaySparkline>().ToArray();
                    Assert.HasCount(3, graphs);
                    Assert.IsTrue(graphs.All(graph => graph.Samples.Count == 4));
                }
                finally
                {
                    view.CloseForApplicationExit();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Checks that the settings preview displays the reset warning but does not close or restart on confirmation.
        /// </summary>
        [TestMethod]
        public async Task SettingsPreviewShowsTheResetActionWithoutRestarting()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(async () =>
            {
                // Arrange
                var model    = HardwareMonitorDesignData.SettingsWindow;
                var selected = model.SelectedGeneralSettingsCategory;
                var view     = new SettingsWindow { DataContext = model };

                try
                {
                    view.Show();
                    Dispatcher.UIThread.RunJobs();

                    var categories = view.GetVisualDescendants().OfType<ListBox>().Single(list =>
                        ReferenceEquals(list.ItemsSource, model.GeneralSettingsCategories));
                    var reset = view.GetVisualDescendants().OfType<Button>().Single(button =>
                        Equals(button.Content, LanguageResources.FullResetHeader));
                    var folder = view.GetVisualDescendants().OfType<Button>().Single(button =>
                        Equals(button.Content, LanguageResources.SettingsFolderOpenHeader));

                    // Act
                    categories.SelectedItem = model.GeneralSettingsCategories.Single(item =>
                        item.Value == GeneralSettingsCategory.ApplicationData);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(reset.IsEffectivelyVisible);
                    Assert.IsTrue(reset.IsEffectivelyEnabled);
                    Assert.AreEqual(LanguageResources.FullResetConfirmation, ToolTip.GetTip(reset));

                    // Act
                    Click(view, reset);
                    await model.FullResetCommand.ExecutionTask;
                    Click(view, folder);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(view.IsVisible);
                    Assert.IsTrue(reset.IsEffectivelyEnabled);
                    Assert.IsTrue(string.IsNullOrEmpty(model.StatusText));
                }
                finally
                {
                    view.Close();
                    model.SelectedGeneralSettingsCategory = selected;
                }

                return true;
            }, CancellationToken.None);
        }

        #endregion

        #region Private

        /// <summary>
        /// Clicks an action button in the supplied offscreen preview.
        /// </summary>
        /// <param name="view">The window receiving the simulated pointer input.</param>
        /// <param name="button">The action to invoke.</param>
        private static void Click(Window view, Button button)
        {
            var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), view);
            Assert.IsNotNull(point);
            view.MouseDown(point.Value, MouseButton.Left, RawInputModifiers.None);
            view.MouseUp(point.Value, MouseButton.Left, RawInputModifiers.None);
            Dispatcher.UIThread.RunJobs();
        }

        #endregion
    }
}
