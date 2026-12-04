// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Data;
using BlackSharp.HardwareMonitor.UI.MockData;
using BlackSharp.HardwareMonitor.UI.Views;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.UI.Avalonia.TreeDataGrid;
using BlackSharp.UI.Avalonia.TreeDataGrid.Primitives;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies routed interactions, focus and auxiliary windows in the offscreen main window.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class MainWindowInteractionTests
    {
        #region Public

        /// <summary>
        /// Verifies opening search by shortcut, keyboard navigation among result buttons and restoration of focus.
        /// </summary>
        [TestMethod]
        public async Task SearchShortcutsTransferFocusBetweenInputAndResults()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                using var model = CreateViewModel();
                var window = new MainWindow { DataContext = model, Width = 1100, Height = 700 };

                try
                {
                    model.StartAsync().GetAwaiter().GetResult();
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var searchBox    = window.FindControl<TextBox>("HardwareSearchTextBox");
                    var searchButton = window.FindControl<Button>("HardwareSearchButton");
                    var resultList   = window.FindControl<ItemsControl>("HardwareSearchResultsList");

                    // Act
                    var opened = PressKey(window, Key.F, KeyModifiers.Control);
                    searchBox.Text = "CPU Package";
                    var movedToResults = PressKey(searchBox, Key.Tab);
                    var buttons = resultList.GetVisualDescendants()
                        .OfType<Button>()
                        .Where(button => button.Name == "HardwareSearchResultButton")
                        .ToArray();

                    // Assert
                    Assert.IsTrue(opened.Handled);
                    Assert.IsTrue(model.Search.IsOpen);
                    Assert.IsTrue(movedToResults.Handled);
                    Assert.IsTrue(buttons.Length >= 2);
                    Assert.IsTrue(buttons[0].IsFocused);

                    // Act
                    var movedForward = PressKey(buttons[0], Key.Down);

                    // Assert
                    Assert.IsTrue(movedForward.Handled);
                    Assert.IsTrue(buttons[1].IsFocused);

                    // Act
                    var movedBack = PressKey(buttons[1], Key.Up);

                    // Assert
                    Assert.IsTrue(movedBack.Handled);
                    Assert.IsTrue(buttons[0].IsFocused);

                    // Act
                    var returnedToInput = PressKey(buttons[0], Key.Tab, KeyModifiers.Shift);
                    var focusedInput = searchBox.IsFocused;
                    var dismissed    = PressKey(searchBox, Key.Escape);

                    // Assert
                    Assert.IsTrue(returnedToInput.Handled);
                    Assert.IsTrue(focusedInput);
                    Assert.IsTrue(dismissed.Handled);
                    Assert.IsFalse(model.Search.IsOpen);
                    Assert.IsTrue(searchButton.IsFocused);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that search actions toggle the matching sensor's favorite and OSD states.
        /// Verify that the results stay open and the selection remains unchanged.
        /// </summary>
        [TestMethod]
        public async Task SearchActionsUpdateTheMatchingSensorAndKeepTheResultsOpen()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                using var model = CreateViewModel();
                var window = new MainWindow { DataContext = model, Width = 1100, Height = 700 };

                try
                {
                    model.StartAsync().GetAwaiter().GetResult();
                    window.Show();

                    model.Search.OpenCommand.Execute(null);
                    model.Search.Query = "CPU Package";

                    Dispatcher.UIThread.RunJobs();

                    var result     = model.Search.Results.First(item => item.Node.CanFavoriteSensor && item.Name == "CPU Package");
                    var selection  = model.Search.SelectedNode;
                    var resultList = window.FindControl<ItemsControl>("HardwareSearchResultsList");
                    var buttons    = resultList.GetVisualDescendants().OfType<Button>().Where(button => ReferenceEquals(button.DataContext, result));

                    var favorite   = buttons.Single(button => button.Name == "HardwareSearchFavoriteButton");
                    var pin        = buttons.Single(button => button.Name == "HardwareSearchPinButton");

                    // Act
                    ClickControl(window, favorite, MouseButton.Left);

                    // Assert
                    Assert.IsTrue(result.Node.IsFavoriteSensor);
                    Assert.AreEqual(LanguageResources.FavoriteSensorRemove, AutomationProperties.GetName(favorite));

                    Assert.IsTrue(model.Search.IsOpen);
                    Assert.AreSame(selection, model.Search.SelectedNode);

                    // Act
                    ClickControl(window, favorite, MouseButton.Left);
                    ClickControl(window, pin, MouseButton.Left);

                    // Assert
                    Assert.IsFalse(result.Node.IsFavoriteSensor);
                    Assert.IsTrue(result.Node.IsPinnedToOnScreenDisplay);
                    Assert.HasCount(1, model.OnScreenDisplay.Rows);

                    Assert.AreEqual(LanguageResources.OnScreenDisplayRemoveSensorHeader, AutomationProperties.GetName(pin));
                    Assert.AreEqual(LanguageResources.OnScreenDisplayRemoveSensorHeader, ToolTip.GetTip(pin));

                    Assert.IsTrue(model.Search.IsOpen);

                    Assert.AreEqual("CPU Package", model.Search.Query);
                    Assert.AreSame(selection, model.Search.SelectedNode);

                    // Act
                    ClickControl(window, pin, MouseButton.Left);

                    // Assert
                    Assert.IsFalse(result.Node.IsPinnedToOnScreenDisplay);
                    Assert.IsEmpty(model.OnScreenDisplay.Rows);

                    Assert.AreEqual(LanguageResources.OnScreenDisplayPinSensorHeader, AutomationProperties.GetName(pin));
                    Assert.AreEqual(LanguageResources.OnScreenDisplayPinSensorHeader, ToolTip.GetTip(pin));

                    Assert.IsTrue(model.Search.IsOpen);

                    Assert.AreEqual("CPU Package", model.Search.Query);
                    Assert.AreSame(selection, model.Search.SelectedNode);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that an expanded search scrollbar leaves the OSD pin button clear and clickable.
        /// </summary>
        [TestMethod]
        public async Task ExpandedSearchScrollBarLeavesThePinButtonClickable()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                using var model = CreateViewModel();
                var window = new MainWindow { DataContext = model, Width = 1100, Height = 700 };

                try
                {
                    model.StartAsync().GetAwaiter().GetResult();
                    window.Show();

                    model.Search.OpenCommand.Execute(null);
                    model.Search.Query = "e";

                    Dispatcher.UIThread.RunJobs();

                    var scrollViewer = window.FindControl<ScrollViewer>("HardwareSearchResultsScrollViewer");

                    var scrollBar = scrollViewer.GetVisualDescendants().OfType<ScrollBar>()
                        .Single(bar => bar.Name == "PART_VerticalScrollBar");

                    var pin = scrollViewer.GetVisualDescendants().OfType<Button>()
                        .First(button => button.Name == "HardwareSearchPinButton" && button.IsEffectivelyVisible);

                    // Expand the scrollbar without changing how the scroll viewer lays out its content.
                    scrollBar.AllowAutoHide = false;
                    pin.BringIntoView();
                    Dispatcher.UIThread.RunJobs();

                    var pinRight = pin.TranslatePoint(new Point(pin.Bounds.Width, 0), window);
                    var barLeft  = scrollBar.TranslatePoint(default, window);

                    // Assert
                    Assert.IsTrue(scrollViewer.ScrollBarMaximum.Y > 0);
                    Assert.IsTrue(scrollBar.IsEffectivelyVisible && scrollBar.IsExpanded);

                    Assert.IsNotNull(pinRight);
                    Assert.IsNotNull(barLeft);

                    Assert.IsTrue(pinRight.Value.X < barLeft.Value.X);

                    var node = (HardwareTreeNodeViewModel)pin.CommandParameter;
                    Assert.IsFalse(node.IsPinnedToOnScreenDisplay);

                    // Act
                    ClickControl(window, pin, MouseButton.Left);

                    // Assert
                    Assert.IsTrue(node.IsPinnedToOnScreenDisplay);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies Enter flushes the delayed search text and selects the first matching hardware row.
        /// </summary>
        [TestMethod]
        public async Task SearchAcceptanceSelectsTheMatchingHardwareRow()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                using var model = CreateViewModel();
                var window = new MainWindow { DataContext = model, Width = 1100, Height = 700 };

                try
                {
                    model.StartAsync().GetAwaiter().GetResult();
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var searchBox = window.FindControl<TextBox>("HardwareSearchTextBox");
                    var grid      = window.FindControl<TreeDataGrid>("HardwareDataGrid");
                    model.Search.OpenCommand.Execute(null);
                    Dispatcher.UIThread.RunJobs();
                    searchBox.Text = "CPU Package";

                    // Act
                    var accepted = PressKey(searchBox, Key.Enter);

                    // Assert
                    Assert.IsTrue(accepted.Handled);
                    Assert.IsFalse(model.Search.IsOpen);
                    Assert.IsInstanceOfType<HardwareTreeNodeViewModel>(grid.SelectedItem);
                    var selected = (HardwareTreeNodeViewModel)grid.SelectedItem;
                    Assert.IsFalse(string.IsNullOrEmpty(selected.SensorID));
                    Assert.AreEqual("CPU Package", selected.Name);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that clicking or right-clicking another tab keeps its actions bound to that tab.
        /// </summary>
        [TestMethod]
        public async Task ConnectionActionsUseTheClickedTabAndClearTheirContextOnClose()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                using var model = CreateViewModel();
                var window = new MainWindow { DataContext = model, Width = 1100, Height = 700 };

                try
                {
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var selected = model.SelectedSession;
                    var other    = model.Sessions.Single(item => !ReferenceEquals(item, selected));
                    var button   = window.GetVisualDescendants().OfType<Button>().Single(item =>
                        ReferenceEquals(item.DataContext, other)
                        && AutomationProperties.GetName(item) == LanguageResources.ConnectionActionsHeader);

                    var menu = (ContextMenu)window.Resources["ConnectionActionsMenu"];

                    // Act
                    var clicked = new RoutedEventArgs(Button.ClickEvent);
                    button.RaiseEvent(clicked);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(clicked.Handled);
                    Assert.IsTrue(menu.IsOpen);
                    Assert.AreEqual(PlacementMode.BottomEdgeAlignedRight, menu.Placement);
                    var context = (ConnectionActionsMenuContext)menu.DataContext;
                    Assert.AreSame(other, context.Session);
                    Assert.AreSame(selected, model.SelectedSession);

                    // Act
                    menu.Close();
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsNull(menu.DataContext);

                    // Act
                    RequestPointerContext(window, button.FindAncestorOfType<Grid>());

                    // Assert
                    Assert.IsTrue(menu.IsOpen);
                    Assert.AreEqual(PlacementMode.Pointer, menu.Placement);
                    Assert.AreSame(other, ((ConnectionActionsMenuContext)menu.DataContext).Session);
                    Assert.AreSame(selected, model.SelectedSession);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies the sensor shortcut targets the selected row and a different session closes its action menu.
        /// </summary>
        [TestMethod]
        public async Task SwitchSessionClosesTheSelectedSensorActions()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                using var model = CreateViewModel();
                var window = new MainWindow { DataContext = model, Width = 1100, Height = 700 };

                try
                {
                    model.StartAsync().GetAwaiter().GetResult();
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var grid = window.FindControl<TreeDataGrid>("HardwareDataGrid");
                    var selected = SelectRow(window, model);
                    var menu = (ContextMenu)window.Resources["SensorActionsMenu"];

                    // Act
                    var shortcut = new KeyEventArgs
                    {
                        RoutedEvent  = InputElement.KeyUpEvent,
                        Key          = Key.F10,
                        KeyModifiers = KeyModifiers.Shift,
                    };
                    grid.RaiseEvent(shortcut);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(shortcut.Handled);
                    Assert.IsTrue(menu.IsOpen);
                    var context = (SensorActionsMenuContext)menu.DataContext;
                    Assert.AreSame(selected, context.Sensor);
                    Assert.IsTrue(context.CanToggleFavorite);

                    // Act
                    model.SelectedSession = model.Sessions.Single(item => !ReferenceEquals(item, model.SelectedSession));
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsFalse(menu.IsOpen);
                    Assert.IsNull(menu.DataContext);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that a pointer context gesture opens sensor actions only for a sensor row.
        /// </summary>
        [TestMethod]
        public async Task PointerContextTargetsOnlySensorRows()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                using var model = CreateViewModel();
                var window = new MainWindow { DataContext = model, Width = 1100, Height = 700 };

                try
                {
                    model.StartAsync().GetAwaiter().GetResult();
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var grid = window.FindControl<TreeDataGrid>("HardwareDataGrid");
                    var selected = SelectRow(window, model);
                    var rows = grid.GetVisualDescendants().OfType<TreeDataGridRow>().ToArray();
                    var sensorRow = rows.Single(row => ReferenceEquals(row.DataContext, selected));
                    var hardwareRow = rows.First(row => row.DataContext is HardwareTreeNodeViewModel { HasSensorActions: false });
                    var menu = (ContextMenu)window.Resources["SensorActionsMenu"];

                    // Act
                    RequestPointerContext(window, hardwareRow);

                    // Assert
                    Assert.IsFalse(menu.IsOpen);
                    Assert.IsNull(menu.DataContext);

                    // Act
                    RequestPointerContext(window, sensorRow);

                    // Assert
                    Assert.IsTrue(menu.IsOpen);
                    Assert.AreEqual(PlacementMode.Pointer, menu.Placement);
                    var context = (SensorActionsMenuContext)menu.DataContext;
                    Assert.AreSame(selected, context.Sensor);
                    Assert.IsTrue(context.CanPinOnScreenDisplay);
                    Assert.IsTrue(context.CanToggleFavorite);

                    // Arrange
                    menu.Close();
                    Dispatcher.UIThread.RunJobs();
                    var actionButton = sensorRow.GetVisualDescendants().OfType<Button>().Single(item =>
                        AutomationProperties.GetName(item) == LanguageResources.SensorActionsHeader);

                    // Act
                    var click = new RoutedEventArgs(Button.ClickEvent);
                    actionButton.RaiseEvent(click);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(click.Handled);
                    Assert.IsTrue(menu.IsOpen);
                    Assert.AreEqual(PlacementMode.BottomEdgeAlignedRight, menu.Placement);
                    Assert.AreSame(selected, ((SensorActionsMenuContext)menu.DataContext).Sensor);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Checks that the alias editor discards changes on Escape.
        /// Confirming an edit saves the new alias and closes the flyout.
        /// </summary>
        [TestMethod]
        public async Task FavoriteAliasFlyoutRestoresTheSavedValueUntilConfirmed()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                using var model = CreateViewModel();
                var window = new MainWindow { DataContext = model, Width = 1100, Height = 700 };

                try
                {
                    model.StartAsync().GetAwaiter().GetResult();
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var selected = SelectRow(window, model);
                    model.Favorites.ToggleSensorCommand.Execute(selected);
                    model.Favorites.ShowFavoritesCommand.Execute(null);
                    Dispatcher.UIThread.RunJobs();

                    var favorite = model.Favorites.Rows.Single();
                    var button = window.GetVisualDescendants().OfType<Button>().Single(item =>
                        ReferenceEquals(item.DataContext, favorite)
                        && AutomationProperties.GetName(item) == LanguageResources.FavoriteSensorAlias);
                    var flyout = (Flyout)button.Flyout;
                    favorite.AliasDraft = "Unsaved before opening";

                    // Act
                    flyout.ShowAt(button);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(flyout.IsOpen);
                    var editor = (Control)flyout.Content;
                    var textBox = editor.GetVisualDescendants().OfType<TextBox>().Single();
                    Assert.AreSame(favorite, editor.DataContext);
                    Assert.IsTrue(string.IsNullOrEmpty(textBox.Text));

                    // Act
                    textBox.Text = "Discard this alias";
                    var escaped = PressKey(textBox, Key.Escape);

                    // Assert
                    Assert.IsTrue(escaped.Handled);
                    Assert.IsFalse(flyout.IsOpen);
                    Assert.AreEqual("CPU Package", favorite.DisplayName);

                    // Act
                    flyout.ShowAt(button);
                    Dispatcher.UIThread.RunJobs();
                    Assert.IsTrue(string.IsNullOrEmpty(textBox.Text));
                    textBox.Text = "My CPU";
                    favorite.ConfirmAliasCommand.Execute(null);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.AreEqual("My CPU", favorite.DisplayName);
                    Assert.IsFalse(flyout.IsOpen);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Checks that clicking a favorite selects its source tab and focuses the selected hardware row's grid.
        /// </summary>
        [TestMethod]
        public async Task ClickingFavoriteRevealsItsSensorInTheSourceTab()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                using var model = CreateViewModel();
                var window = new MainWindow { DataContext = model, Width = 1100, Height = 700 };

                try
                {
                    model.StartAsync().GetAwaiter().GetResult();
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var initial = model.SelectedSession;
                    var source  = model.Sessions.Single(item => item != initial);
                    model.SelectedSession = source;

                    var sensor = SelectRow(window, model);
                    Assert.IsNotNull(sensor);

                    model.Favorites.ToggleSensorCommand.Execute(sensor);
                    model.SelectedSession = initial;
                    model.Favorites.ShowFavoritesCommand.Execute(null);

                    Dispatcher.UIThread.RunJobs();

                    var favorite = model.Favorites.Rows.Single();

                    var button   = window.GetVisualDescendants().OfType<Button>().Single(item =>
                        ReferenceEquals(item.DataContext, favorite)
                     && ReferenceEquals(item.Command, model.NavigateToFavoriteCommand));

                    var point = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window);
                    Assert.IsNotNull(point);

                    // Act
                    window.MouseDown(point.Value, MouseButton.Left, RawInputModifiers.None);
                    window.MouseUp(point.Value, MouseButton.Left, RawInputModifiers.None);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    var grid = window.FindControl<TreeDataGrid>("HardwareDataGrid");
                    Assert.IsNotNull(grid);

                    Assert.AreSame(source, model.SelectedSession);
                    Assert.IsFalse(model.Favorites.IsVisible);

                    Assert.AreSame(sensor, grid.SelectedItem);
                    Assert.IsTrue(grid.IsKeyboardFocusWithin);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that closing the main window closes its overlay. The saved visibility preference stays enabled.
        /// </summary>
        [TestMethod]
        public async Task MainWindowClosesItsOverlayWithoutDisablingIt()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                using var model = CreateViewModel();
                var window       = new MainWindow { DataContext = model, Width = 1100, Height = 700 };
                var overlays     = new List<OnScreenDisplayWindow>();
                using var opened = Window.WindowOpenedEvent.AddClassHandler<OnScreenDisplayWindow>(
                    (overlay, _) => overlays.Add(overlay));

                try
                {
                    // Act
                    model.OnScreenDisplay.IsEnabled = true;
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsEmpty(overlays);

                    // Act
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    var first = overlays.Single();
                    Assert.IsTrue(first.IsVisible);
                    Assert.AreSame(model.OnScreenDisplay, first.DataContext);

                    // Act
                    model.OnScreenDisplay.IsEnabled = false;
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsFalse(first.IsVisible);

                    // Act
                    model.OnScreenDisplay.IsEnabled = true;
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.HasCount(2, overlays);
                    var current = overlays[1];
                    Assert.AreNotSame(first, current);
                    Assert.IsTrue(current.IsVisible);

                    // Act
                    window.Close();
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsFalse(current.IsVisible);
                    Assert.IsTrue(model.OnScreenDisplay.IsEnabled);
                }
                finally
                {
                    if (window.IsVisible)
                    {
                        window.Close();
                    }
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Checks that an export focuses the busy overlay and blocks the underlying controls.
        /// The previously focused control regains focus when the export finishes.
        /// </summary>
        [TestMethod]
        public async Task PendingExportFocusesTheBusyOverlayAndRestoresContentFocus()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(async () =>
            {
                // Arrange
                var export = new PendingExportService();
                using var model = CreateViewModel(export);
                var window = new MainWindow { DataContext = model, Width = 1100, Height = 700 };

                try
                {
                    await model.StartAsync();
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var searchButton = window.FindControl<Button>("HardwareSearchButton");
                    var busyOverlay  = window.FindControl<Control>("BusyOverlay");
                    searchButton.Focus();
                    Assert.IsTrue(searchButton.IsFocused);
                    Assert.IsTrue(model.ExportCommand.CanExecute(model.SelectedSession));

                    // Act
                    var saving = model.ExportCommand.ExecuteAsync(model.SelectedSession);
                    Dispatcher.UIThread.RunJobs();
                    var blockedShortcut = PressKey(window, Key.F, KeyModifiers.Control);
                    var focused = window.FocusInitialNavigationTarget();

                    // Assert
                    Assert.IsTrue(model.IsBusy);
                    Assert.IsTrue(focused);
                    Assert.IsTrue(busyOverlay.IsFocused);
                    Assert.IsFalse(searchButton.IsEffectivelyEnabled);
                    Assert.IsTrue(blockedShortcut.Handled);
                    Assert.IsFalse(model.Search.IsOpen);

                    // Act
                    export.Complete();
                    await saving;
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsFalse(model.IsBusy);
                    Assert.IsFalse(busyOverlay.IsVisible);
                    Assert.IsTrue(searchButton.IsFocused);
                }
                finally
                {
                    export.Complete();
                    window.Close();
                }

                return true;
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that Ctrl+Tab shows the connection details. Releasing Ctrl activates the previewed tab.
        /// </summary>
        [TestMethod]
        public async Task TabSwitcherPreviewsConnectionDetailsUntilControlIsReleased()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                using var model = CreateViewModel();
                var window = new MainWindow { DataContext = model, Width = 1100, Height = 700 };

                try
                {
                    model.StartAsync().GetAwaiter().GetResult();
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var selected = model.SelectedSession;
                    var other    = model.Sessions.Single(item => !ReferenceEquals(item, selected));

                    // Act
                    var shortcut = PressKey(window, Key.Tab, KeyModifiers.Control);

                    // Assert
                    var switcher = window.GetVisualDescendants().OfType<ListBox>().Single(list => list.Classes.Contains("tab-switcher-items"));
                    var preview  = switcher.ContainerFromItem(other);
                    var lines    = preview.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible)
                        .Select(text => text.Text).ToArray();
                    Assert.IsTrue(shortcut.Handled);
                    Assert.AreSame(other, switcher.SelectedItem);
                    Assert.AreSame(selected, model.SelectedSession);
                    CollectionAssert.IsSubsetOf(new[] { other.DisplayName, other.ConnectionSummary, other.OperatingSystemDescription }, lines);
                    Assert.IsTrue(preview.GetVisualDescendants().OfType<Ellipse>().Any(indicator =>
                        indicator.IsEffectivelyVisible && indicator.Classes.Contains("connected")));

                    // Act
                    var released = new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.LeftCtrl };
                    window.RaiseEvent(released);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(released.Handled);
                    Assert.AreSame(other, model.SelectedSession);
                    Assert.IsFalse(window.GetVisualDescendants().OfType<ListBox>().Any(list => list.Classes.Contains("tab-switcher-items")));
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies the detection details distinguish failed providers from those that discovered hardware.
        /// </summary>
        [TestMethod]
        public async Task DetectionDetailsShowTheFailedProviderAndItsReason()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                using var model = CreateViewModel();
                var window = new MainWindow { DataContext = model, Width = 1100, Height = 700 };

                try
                {
                    model.StartAsync().GetAwaiter().GetResult();
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var button = window.GetVisualDescendants().OfType<Button>().Single(control =>
                        Equals(ToolTip.GetTip(control), LanguageResources.DetectionStatusToolTip));
                    var flyout = (Flyout)button.Flyout;

                    // Act
                    flyout.ShowAt(button);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(flyout.IsOpen);
                    var content = (Control)flyout.Content;
                    var texts   = content.GetVisualDescendants().OfType<TextBlock>()
                        .Where(text => text.IsEffectivelyVisible).ToArray();
                    var failureText = texts.Single(text => text.Text?.Contains("SMBus access failed.", StringComparison.Ordinal) == true);
                    var failure     = (ProviderDetectionStatusViewModel)failureText.DataContext;
                    var detected    = model.ProviderDetectionStatuses.First(status => status.IsDetected);
                    Assert.IsTrue(failure.IsWarning);
                    Assert.IsTrue(texts.Any(text => ReferenceEquals(text.DataContext, failure) && text.Text == failure.Name));
                    CollectionAssert.Contains(texts.Where(text => ReferenceEquals(text.DataContext, detected)).Select(text => text.Text).ToArray(),
                        detected.Status);

                    var indicators = content.GetVisualDescendants().OfType<Ellipse>().ToArray();
                    Assert.AreNotEqual(
                        indicators.Single(indicator => ReferenceEquals(indicator.DataContext, failure) && indicator.IsEffectivelyVisible).Fill,
                        indicators.Single(indicator => ReferenceEquals(indicator.DataContext, detected) && indicator.IsEffectivelyVisible).Fill);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies an expanded storage row presents usage-validation evidence as a distinct drive warning.
        /// </summary>
        [TestMethod]
        public async Task DriveUsageBannerShowsTheEvidenceUnderTheAffectedDrive()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                using var model = CreateViewModel();
                var window = new MainWindow { DataContext = model, Width = 1100, Height = 800 };

                try
                {
                    model.StartAsync().GetAwaiter().GetResult();
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var grid  = window.FindControl<TreeDataGrid>("HardwareDataGrid");
                    var drive = SelectRow(window, model, "External USB drive");

                    // Act
                    drive.IsExpanded = true;
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    var warning = drive.Children.Single(child => child.IsDriveUsageBanner);
                    var row     = grid.GetVisualDescendants().OfType<TreeDataGridRow>().Single(item =>
                        ReferenceEquals(item.DataContext, warning));

                    var visibleText = row.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible)
                        .Select(text => text.Text).ToArray();

                    CollectionAssert.Contains(visibleText, LanguageResources.DriveUsageDiscrepancy);
                    CollectionAssert.Contains(visibleText, "Drive logs report 18,000 operating hours; the standard counter reports 12.");
                    Assert.IsFalse(warning.IsDriveAuthenticityBanner);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Checks that a sensor with all three states active displays separate warning, pinned, and favorite icons.
        /// The accessible help text names all three states.
        /// </summary>
        [TestMethod]
        public async Task SensorActionIndicatorsStayDistinctWhenAllStatesAreActive()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(() =>
            {
                // Arrange
                using var model = CreateViewModel(includeDesignerPresentation: true);
                var window = new MainWindow { DataContext = model, Width = 1100, Height = 700 };

                try
                {
                    model.StartAsync().GetAwaiter().GetResult();
                    window.Show();
                    Dispatcher.UIThread.RunJobs();
                    var selected = SelectRow(window, model);

                    var actions = window.GetVisualDescendants().OfType<Button>().Single(button =>
                        AutomationProperties.GetName(button) == LanguageResources.SensorActionsHeader
                        && ReferenceEquals(button.DataContext, selected));

                    // Act
                    model.OnScreenDisplay.PinSensorCommand.Execute(selected);
                    model.Favorites.ToggleSensorCommand.Execute(selected);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    var markers = actions.GetVisualDescendants().OfType<Image>().ToArray();
                    var warning = markers.Single(image => image.Classes.Contains("configured"));
                    var pinned  = markers.Single(image => image.Classes.Contains("pinned"));
                    var favorite = markers.Single(image => image.Classes.Contains("favorite"));
                    Assert.HasCount(3, new[] { warning.Source, pinned.Source, favorite.Source }.Distinct().ToArray());
                    Assert.IsTrue(markers.All(image => image.IsEffectivelyVisible && image.Source != null && image.Width == image.Height));

                    var accessible = AutomationProperties.GetHelpText(actions);
                    StringAssert.Contains(accessible, LanguageResources.SensorStatusWarningConfigured);
                    StringAssert.Contains(accessible, LanguageResources.SensorStatusPinnedToOnScreenDisplay);
                    StringAssert.Contains(accessible, LanguageResources.SensorStatusFavorite);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates two independent sessions with simulated hardware.
        /// </summary>
        /// <param name="exportService">The hardware export service, if the test controls an export.</param>
        /// <param name="includeDesignerPresentation">Whether to include preview warnings and other display-only states.</param>
        /// <returns>The main-window model for one test.</returns>
        private static MainWindowViewModel CreateViewModel(
            IHardwareExportService exportService = null,
            bool includeDesignerPresentation = false)
        {
            var settings = new HardwareMonitorSettings
            {
                SelectedConnectionProfileID = "first",
                ConnectionProfiles = new List<HardwareMonitorConnectionProfile>
                {
                    CreateProfile("first", "First system", "127.0.0.1"),
                    CreateProfile("second", "Second system", "second.example.invalid"),
                },
            };
            var store = new MockHardwareMonitorSettingsStore();

            return new MainWindowViewModel(
                null,
                new MockApplicationThemeService(),
                new MockSettingsDialogService(),
                exportService ?? new MockHardwareExportService(),
                new MockApplicationUpdateService(),
                settings,
                store,
                store,
                new MockHardwareMonitorFontService(),
                new MockHardwareMonitorClientFactory(includeDesignerPresentation));
        }

        /// <summary>
        /// Creates a profile represented by the mock client factory.
        /// </summary>
        /// <param name="id">The session identifier.</param>
        /// <param name="name">The display name.</param>
        /// <param name="host">The host used to select mock data.</param>
        /// <returns>The test profile.</returns>
        private static HardwareMonitorConnectionProfile CreateProfile(string id, string name, string host)
        {
            return new HardwareMonitorConnectionProfile
            {
                ID                = id,
                Name              = name,
                ConnectionOptions = new HardwareMonitorConnectionOptions { Host = host, Port = 42101 },
            };
        }

        /// <summary>
        /// Selects the first matching row through the hardware search.
        /// </summary>
        /// <param name="window">The window displaying the hardware tree.</param>
        /// <param name="model">The active hardware-search model.</param>
        /// <param name="query">The hardware or sensor name to search for.</param>
        /// <returns>The selected row's model.</returns>
        private static HardwareTreeNodeViewModel SelectRow(MainWindow window, MainWindowViewModel model, string query = "CPU Package")
        {
            model.Search.OpenCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();

            var searchBox = window.FindControl<TextBox>("HardwareSearchTextBox");
            searchBox.Text = query;
            PressKey(searchBox, Key.Enter);

            var grid = window.FindControl<TreeDataGrid>("HardwareDataGrid");

            return (HardwareTreeNodeViewModel)grid.SelectedItem;
        }

        /// <summary>
        /// Right-clicks the indicated control in the offscreen main window.
        /// </summary>
        /// <param name="window">The root receiving the simulated pointer input.</param>
        /// <param name="target">The control receiving the context gesture.</param>
        private static void RequestPointerContext(MainWindow window, Control target)
        {
            ClickControl(window, target, MouseButton.Right);
        }

        /// <summary>
        /// Clicks the center of the indicated control in the offscreen window.
        /// </summary>
        /// <param name="window">The root receiving the pointer input.</param>
        /// <param name="target">The control receiving the click.</param>
        /// <param name="button">The pressed mouse button.</param>
        private static void ClickControl(MainWindow window, Control target, MouseButton button)
        {
            var point = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window);

            Assert.IsNotNull(point);

            window.MouseDown(point.Value, button, RawInputModifiers.None);
            window.MouseUp(point.Value, button, RawInputModifiers.None);

            Dispatcher.UIThread.RunJobs();
        }

        /// <summary>
        /// Raises a routed key event and processes any queued focus changes.
        /// </summary>
        /// <param name="target">The control receiving the key.</param>
        /// <param name="key">The pressed key.</param>
        /// <param name="modifiers">The active keyboard modifiers.</param>
        /// <returns>The routed key event.</returns>
        private static KeyEventArgs PressKey(Control target, Key key, KeyModifiers modifiers = KeyModifiers.None)
        {
            var args = new KeyEventArgs
            {
                RoutedEvent  = InputElement.KeyDownEvent,
                Key          = key,
                KeyModifiers = modifiers,
            };

            target.RaiseEvent(args);
            Dispatcher.UIThread.RunJobs();

            return args;
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Simulates an export that stays pending until the fixture completes it.
        /// </summary>
        private sealed class PendingExportService : IHardwareExportService
        {
            #region Fields

            /// <summary>
            /// Completes the simulated export.
            /// </summary>
            private readonly TaskCompletionSource<bool> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

            #endregion

            #region Public

            /// <summary>
            /// Completes the simulated save with a negative result.
            /// </summary>
            public void Complete()
            {
                _completion.TrySetResult(false);
            }

            /// <inheritdoc/>
            public Task<HardwareExportOptions> SelectOptionsAsync(CancellationToken cancellationToken)
            {
                return Task.FromResult(new HardwareExportOptions { IncludeScreenshot = false });
            }

            /// <inheritdoc/>
            public Task<string> SelectSensorRecordingFolderAsync(CancellationToken cancellationToken)
            {
                throw new NotSupportedException();
            }

            /// <inheritdoc/>
            public Task<bool> SaveExportAsync(
                HardwareExportOptions options,
                SensorScreenshotExportRequest screenshotRequest,
                IHardwareExportSource source,
                CancellationToken cancellationToken)
            {
                return _completion.Task.WaitAsync(cancellationToken);
            }

            #endregion
        }

        #endregion
    }
}
