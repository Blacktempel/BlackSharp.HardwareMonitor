// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Controls;
using BlackSharp.HardwareMonitor.UI.Data;
using BlackSharp.UI.Avalonia.TreeDataGrid.Primitives;
using System.ComponentModel;

namespace BlackSharp.HardwareMonitor.UI.Views
{
    /// <summary>
    /// Displays connection tabs and the selected session's hardware tree.
    /// </summary>
    public sealed partial class MainWindow : HardwareMonitorWindow
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="MainWindow"/> class.
        /// </summary>
        public MainWindow()
        {
            InitializeComponent();

            _connectionActionsMenu = (ContextMenu)Resources[ConnectionActionsMenuResourceKey];
            _sensorActionsMenu     = (ContextMenu)Resources[SensorActionsMenuResourceKey];

            HardwareSearchTextBox    .AddHandler(InputElement.KeyDownEvent, OnSearchTextBoxKeyDown, RoutingStrategies.Tunnel, true);
            HardwareSearchResultsList.AddHandler(InputElement.KeyDownEvent, OnSearchResultsKeyDown, RoutingStrategies.Tunnel, true);

            AddHandler(InputElement.GotFocusEvent, OnWindowGotFocus, RoutingStrategies.Bubble, true);

            DataContextChanged += OnDataContextChanged;
            KeyDown            += OnWindowKeyDown;

            Opened             += OnWindowOpened;
            Closing            += OnWindowClosing;
            Closed             += OnWindowClosed;

            _specialEffectTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
            _specialEffectTimer.Tick += OnSpecialEffectTimerTick;

            if (!Design.IsDesignMode)
            {
                _specialEffectTimer.Start();
            }
        }

        #endregion

        #region Fields

        /// <summary>
        /// Identifies the shared connection actions menu in the window resources.
        /// </summary>
        private const string ConnectionActionsMenuResourceKey = "ConnectionActionsMenu";

        /// <summary>
        /// Identifies the navigation button in each hardware search result.
        /// </summary>
        private const string HardwareSearchResultButtonName = "HardwareSearchResultButton";

        /// <summary>
        /// Identifies the shared sensor actions menu in the window resources.
        /// </summary>
        private const string SensorActionsMenuResourceKey = "SensorActionsMenu";

        /// <summary>
        /// Contains the menu shared by the connection tabs.
        /// </summary>
        private readonly ContextMenu _connectionActionsMenu;

        /// <summary>
        /// Contains the menu shared by sensor action buttons and the grid's context gestures.
        /// </summary>
        private readonly ContextMenu _sensorActionsMenu;

        /// <summary>
        /// Contains the open favorite rename flyout.
        /// </summary>
        private Flyout _favoriteAliasFlyout;

        /// <summary>
        /// Contains the row edited in the open rename flyout.
        /// </summary>
        private FavoriteSensorRowViewModel _favoriteAliasRow;

        /// <summary>
        /// Holds the main window view model associated with the current event subscriptions.
        /// </summary>
        private MainWindowViewModel             _observedViewModel;

        /// <summary>
        /// Displays pinned sensor readings.
        /// </summary>
        private OnScreenDisplayWindow           _onScreenDisplayWindow;

        /// <summary>
        /// Triggers the special-effect refresh once per minute.
        /// </summary>
        private readonly DispatcherTimer        _specialEffectTimer;

        /// <summary>
        /// Holds the content control saved for focus restoration.
        /// </summary>
        private Control                         _focusedContentBeforeBusy;

        #endregion

        #region Internal

        /// <summary>
        /// Focuses the busy overlay for a busy view model or the add-system button otherwise.
        /// </summary>
        /// <returns><see langword="true"/> when one of the controls receives focus.</returns>
        internal bool FocusInitialNavigationTarget()
        {
            if (_observedViewModel?.IsBusy == true)
            {
                return BusyOverlay.Focus(NavigationMethod.Unspecified);
            }

            return AddSystemButton.Focus(NavigationMethod.Unspecified);
        }

        #endregion

        #region Private

        /// <summary>
        /// Replaces the view-model subscriptions. Updates the overlay visibility and busy focus.
        /// </summary>
        /// <param name="sender">The main window.</param>
        /// <param name="e">The data-context change event.</param>
        private void OnDataContextChanged(object sender, EventArgs e)
        {
            if (_observedViewModel != null)
            {
                _observedViewModel.PropertyChanged                 -= OnMainWindowViewModelPropertyChanged;
                _observedViewModel.Search.NavigationRequested      -= OnSearchNavigationRequested;
                _observedViewModel.Search.FocusRequested           -= OnHardwareSearchFocusRequested;
                _observedViewModel.Search.QueryCleared             -= OnHardwareSearchQueryCleared;
                _observedViewModel.OnScreenDisplay.PropertyChanged -= OnOnScreenDisplayPropertyChanged;
            }

            _observedViewModel = DataContext as MainWindowViewModel;

            if (_observedViewModel != null)
            {
                _observedViewModel.PropertyChanged                 += OnMainWindowViewModelPropertyChanged;
                _observedViewModel.Search.NavigationRequested      += OnSearchNavigationRequested;
                _observedViewModel.Search.FocusRequested           += OnHardwareSearchFocusRequested;
                _observedViewModel.Search.QueryCleared             += OnHardwareSearchQueryCleared;
                _observedViewModel.OnScreenDisplay.PropertyChanged += OnOnScreenDisplayPropertyChanged;
            }

            UpdateOnScreenDisplayWindow();
            UpdateBusyFocus();
        }

        /// <summary>
        /// Updates overlay visibility and busy focus.
        /// </summary>
        /// <param name="sender">The main window.</param>
        /// <param name="e">The opening event.</param>
        private void OnWindowOpened(object sender, EventArgs e)
        {
            UpdateOnScreenDisplayWindow();
            UpdateBusyFocus();
        }

        /// <summary>
        /// Records the focused content control for focus restoration.
        /// </summary>
        /// <param name="sender">The main window.</param>
        /// <param name="e">The focus event.</param>
        private void OnWindowGotFocus(object sender, RoutedEventArgs e)
        {
            if (_observedViewModel?.IsBusy != true
             && e.Source is Control control
             && !ReferenceEquals(control, BusyOverlay))
            {
                _focusedContentBeforeBusy = control;
            }
        }

        /// <summary>
        /// Focuses the busy overlay or restores the preceding content control.
        /// </summary>
        private void UpdateBusyFocus()
        {
            if (_observedViewModel?.IsBusy == true)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (_observedViewModel?.IsBusy == true)
                    {
                        BusyOverlay.Focus();
                    }
                }, DispatcherPriority.Input);

                return;
            }

            var previous = _focusedContentBeforeBusy;
            _focusedContentBeforeBusy = null;

            Dispatcher.UIThread.Post(() =>
            {
                if (_observedViewModel?.IsBusy != true
                 && previous?.IsEffectivelyEnabled == true
                 && previous.IsEffectivelyVisible)
                {
                    previous.Focus();
                }
            }, DispatcherPriority.Input);
        }

        /// <summary>
        /// Updates the overlay window on changes to display visibility.
        /// </summary>
        /// <param name="sender">The on-screen display view model.</param>
        /// <param name="e">The changed property.</param>
        private void OnOnScreenDisplayPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(OnScreenDisplayViewModel.IsVisible))
            {
                UpdateOnScreenDisplayWindow();
            }
        }

        /// <summary>
        /// Applies the on-screen display view model's visibility to the overlay window.
        /// </summary>
        private void UpdateOnScreenDisplayWindow()
        {
            if (!IsVisible || _observedViewModel == null || Design.IsDesignMode)
            {
                return;
            }

            if (_observedViewModel.OnScreenDisplay.IsVisible)
            {
                if (_onScreenDisplayWindow == null)
                {
                    _onScreenDisplayWindow = new OnScreenDisplayWindow
                    {
                        DataContext = _observedViewModel.OnScreenDisplay,
                    };

                    _onScreenDisplayWindow.Closed += OnOnScreenDisplayWindowClosed;
                    _onScreenDisplayWindow.Show();
                }
            }
            else
            {
                _onScreenDisplayWindow?.Close();
            }
        }

        /// <summary>
        /// Releases the closed display window reference.
        /// </summary>
        /// <param name="sender">The display window.</param>
        /// <param name="e">The close event.</param>
        private void OnOnScreenDisplayWindowClosed(object sender, EventArgs e)
        {
            if (sender is OnScreenDisplayWindow window)
            {
                window.Closed -= OnOnScreenDisplayWindowClosed;
            }

            _onScreenDisplayWindow = null;
        }

        /// <summary>
        /// Updates focus on busy-state changes.
        /// Closes the sensor menu on changes to the selected session or hardware collection.
        /// </summary>
        /// <param name="sender">The observed main-window view model.</param>
        /// <param name="e">The view-model property that changed.</param>
        private void OnMainWindowViewModelPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MainWindowViewModel.IsBusy))
            {
                UpdateBusyFocus();

                return;
            }

            if (e.PropertyName != nameof(MainWindowViewModel.SelectedSession)
             && e.PropertyName != nameof(MainWindowViewModel.Hardware))
            {
                return;
            }

            _sensorActionsMenu.Close();
        }

        /// <summary>
        /// Closes the action menus and the on-screen display. Disposes the view model if it implements IDisposable.
        /// </summary>
        /// <param name="sender">The main window.</param>
        /// <param name="e">The window closing event.</param>
        private void OnWindowClosing(object sender, WindowClosingEventArgs e)
        {
            _connectionActionsMenu.Close();
            _sensorActionsMenu.Close();

            _onScreenDisplayWindow?.CloseForApplicationExit();

            if (DataContext is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }

        /// <summary>
        /// Stops the special-effect timer, detaches event handlers and clears the hardware grid source.
        /// </summary>
        /// <param name="sender">The window that closed.</param>
        /// <param name="e">The window close event data.</param>
        private void OnWindowClosed(object sender, EventArgs e)
        {
            DetachFavoriteAliasEditor();

            _specialEffectTimer.Stop();
            _specialEffectTimer.Tick -= OnSpecialEffectTimerTick;

            Opened -= OnWindowOpened;

            HardwareSearchTextBox    .RemoveHandler(InputElement.KeyDownEvent, OnSearchTextBoxKeyDown);
            HardwareSearchResultsList.RemoveHandler(InputElement.KeyDownEvent, OnSearchResultsKeyDown);

            RemoveHandler(InputElement.GotFocusEvent, OnWindowGotFocus);

            KeyDown -= OnWindowKeyDown;

            if (_observedViewModel != null)
            {
                _observedViewModel.PropertyChanged                 -= OnMainWindowViewModelPropertyChanged;
                _observedViewModel.Search.NavigationRequested      -= OnSearchNavigationRequested;
                _observedViewModel.Search.FocusRequested           -= OnHardwareSearchFocusRequested;
                _observedViewModel.Search.QueryCleared             -= OnHardwareSearchQueryCleared;
                _observedViewModel.OnScreenDisplay.PropertyChanged -= OnOnScreenDisplayPropertyChanged;

                _observedViewModel = null;
            }

            HardwareDataGrid.ItemsSource = null;
        }

        /// <summary>
        /// Opens the connection actions menu below the tab's menu button.
        /// </summary>
        /// <param name="sender">The menu button.</param>
        /// <param name="e">The button click event.</param>
        private void OnConnectionActionsClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button button)
            {
                e.Handled = TryOpenConnectionActionsMenu(button, PlacementMode.BottomEdgeAlignedRight);
            }
        }

        /// <summary>
        /// Opens the actions for the tab that received a context gesture.
        /// </summary>
        /// <param name="sender">The tab header grid.</param>
        /// <param name="e">The context gesture and its source.</param>
        private void OnConnectionTabContextRequested(object sender, ContextRequestedEventArgs e)
        {
            if (sender is Grid tabHeader)
            {
                var placement = e.TryGetPosition(null, out _) ? PlacementMode.Pointer : PlacementMode.BottomEdgeAlignedRight;

                e.Handled = TryOpenConnectionActionsMenu(tabHeader, placement);
            }
        }

        /// <summary>
        /// Opens the connection actions menu for the session bound to the anchor.
        /// </summary>
        /// <param name="anchor">The tab header or its menu button.</param>
        /// <param name="placement">The menu position relative to the anchor.</param>
        /// <returns><see langword="true"/> when the menu opens.</returns>
        private bool TryOpenConnectionActionsMenu(Control anchor, PlacementMode placement)
        {
            if (anchor.DataContext is not HardwareMonitorSessionViewModel session
             || DataContext is not MainWindowViewModel viewModel)
            {
                return false;
            }

            _connectionActionsMenu.Close();
            _connectionActionsMenu.DataContext = new ConnectionActionsMenuContext(viewModel, session);
            _connectionActionsMenu.Placement   = placement;
            _connectionActionsMenu.Open(anchor);

            return true;
        }

        /// <summary>
        /// Queues clearing the connection-menu context when the menu is closed.
        /// </summary>
        /// <param name="sender">The connection actions menu.</param>
        /// <param name="e">The menu close event.</param>
        private void OnConnectionActionsMenuClosed(object sender, RoutedEventArgs e)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!_connectionActionsMenu.IsOpen)
                {
                    _connectionActionsMenu.DataContext = null;
                }
            });
        }

        /// <summary>
        /// Opens the sensor actions menu beneath the row's action button.
        /// </summary>
        /// <param name="sender">The action button.</param>
        /// <param name="e">The button click event.</param>
        private void OnSensorActionsClick(object sender, RoutedEventArgs e)
        {
            if (sender is Button button)
            {
                e.Handled = TryOpenSensorActionsMenu(button, PlacementMode.BottomEdgeAlignedRight);
            }
        }

        /// <summary>
        /// Opens the sensor menu for the row that received a context gesture.
        /// </summary>
        /// <param name="sender">The hardware grid.</param>
        /// <param name="e">The context gesture and its source.</param>
        private void OnHardwareSensorContextRequested(object sender, ContextRequestedEventArgs e)
        {
            e.Handled = TryOpenSensorActionsForSource(e.Source, e.TryGetPosition(null, out _));
        }

        /// <summary>
        /// Opens the focused sensor's actions when the sensor shortcut is released.
        /// </summary>
        /// <param name="sender">The hardware grid.</param>
        /// <param name="e">The released key and its source.</param>
        private void OnHardwareGridKeyUp(object sender, KeyEventArgs e)
        {
            if (Global.HotKeys.OpenSensorActions.Matches(e))
            {
                e.Handled = _sensorActionsMenu.IsOpen || TryOpenSensorActionsForSource(e.Source, false);
            }
        }

        /// <summary>
        /// Opens the sensor menu for the row containing the input source.
        /// </summary>
        /// <param name="source">The element that received the input.</param>
        /// <param name="requestedByPointer">Whether to open the menu at the pointer.</param>
        /// <returns><see langword="true"/> when a sensor's menu is opened.</returns>
        private bool TryOpenSensorActionsForSource(object source, bool requestedByPointer)
        {
            if (source is not Visual visual)
            {
                return false;
            }

            var row = visual.FindAncestorOfType<TreeDataGridRow>(true);

            if (row == null && !requestedByPointer && ReferenceEquals(visual, HardwareDataGrid))
            {
                // Find the realized row for the grid's selected item.
                row = HardwareDataGrid.GetVisualDescendants().OfType<TreeDataGridRow>()
                    .FirstOrDefault(item => ReferenceEquals(item.DataContext, HardwareDataGrid.SelectedItem));
            }

            var placement = requestedByPointer ? PlacementMode.Pointer : PlacementMode.BottomEdgeAlignedRight;

            return row != null
                && TryOpenSensorActionsMenu(row, placement);
        }

        /// <summary>
        /// Sets the shared menu's target and opens it when an action is available.
        /// </summary>
        /// <param name="anchor">The sensor row or action button.</param>
        /// <param name="placement">The menu position relative to the anchor.</param>
        /// <returns><see langword="true"/> when the menu is opened.</returns>
        private bool TryOpenSensorActionsMenu(Control anchor, PlacementMode placement)
        {
            if (anchor.DataContext is not HardwareTreeNodeViewModel { HasSensorActions: true } sensor
             || DataContext is not MainWindowViewModel viewModel)
            {
                return false;
            }

            var context = new SensorActionsMenuContext(viewModel, sensor);

            if (!context.HasAvailableActions)
            {
                return false;
            }

            _sensorActionsMenu.Close();
            _sensorActionsMenu.DataContext = context;
            _sensorActionsMenu.Placement   = placement;
            _sensorActionsMenu.Open(anchor);

            return true;
        }

        /// <summary>
        /// Queues clearing the sensor-menu context when the menu is closed.
        /// </summary>
        /// <param name="sender">The sensor actions menu.</param>
        /// <param name="e">The menu close event.</param>
        private void OnSensorActionsMenuClosed(object sender, RoutedEventArgs e)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!_sensorActionsMenu.IsOpen)
                {
                    _sensorActionsMenu.DataContext = null;
                }
            });
        }

        /// <summary>
        /// Loads the confirmed alias into the opened editor and focuses its text box.
        /// </summary>
        /// <param name="sender">The opened rename flyout.</param>
        /// <param name="e">The flyout event.</param>
        private void OnFavoriteAliasOpened(object sender, EventArgs e)
        {
            if (sender is not Flyout { Target.DataContext: FavoriteSensorRowViewModel row, Content: Control editor } flyout)
            {
                return;
            }

            DetachFavoriteAliasEditor();

            _favoriteAliasFlyout = flyout;
            _favoriteAliasRow    = row;

            row.ResetAliasDraft();
            row.AliasConfirmed += OnFavoriteAliasConfirmed;

            editor.DataContext = row;

            var textBox = editor.GetVisualDescendants().OfType<TextBox>().FirstOrDefault();

            textBox?.Focus();
            textBox?.SelectAll();
        }

        /// <summary>
        /// Hides the rename flyout when its alias command is confirmed.
        /// </summary>
        /// <param name="sender">The confirmed favorite row.</param>
        /// <param name="e">The confirmation event.</param>
        private void OnFavoriteAliasConfirmed(object sender, EventArgs e)
        {
            if (ReferenceEquals(sender, _favoriteAliasRow))
            {
                _favoriteAliasFlyout?.Hide();
            }
        }

        /// <summary>
        /// Closes the rename flyout when the dismiss shortcut is pressed.
        /// </summary>
        /// <param name="sender">The rename editor.</param>
        /// <param name="e">The key event.</param>
        private void OnFavoriteAliasKeyDown(object sender, KeyEventArgs e)
        {
            if (Global.HotKeys.Dismiss.Matches(e) && _favoriteAliasFlyout != null)
            {
                _favoriteAliasFlyout.Hide();
                e.Handled = true;
            }
        }

        /// <summary>
        /// Releases the row and flyout references when the editor closes.
        /// </summary>
        /// <param name="sender">The closed rename flyout.</param>
        /// <param name="e">The flyout event.</param>
        private void OnFavoriteAliasClosed(object sender, EventArgs e)
        {
            if (ReferenceEquals(sender, _favoriteAliasFlyout))
            {
                DetachFavoriteAliasEditor();
            }
        }

        /// <summary>
        /// Detaches alias confirmation and clears the active editor references.
        /// </summary>
        private void DetachFavoriteAliasEditor()
        {
            if (_favoriteAliasRow != null)
            {
                _favoriteAliasRow.AliasConfirmed -= OnFavoriteAliasConfirmed;
            }

            _favoriteAliasFlyout = null;
            _favoriteAliasRow    = null;
        }

        /// <summary>
        /// Refreshes the optional event decoration on the UI dispatcher.
        /// </summary>
        /// <param name="sender">The timer that elapsed.</param>
        /// <param name="e">The elapsed event data.</param>
        private void OnSpecialEffectTimerTick(object sender, EventArgs e)
        {
            _observedViewModel?.RefreshSpecialEffect();
        }

        /// <summary>
        /// Executes the hardware-search shortcut when a connection exists and the window is not busy.
        /// </summary>
        /// <param name="sender">The main window.</param>
        /// <param name="e">The key press.</param>
        private void OnWindowKeyDown(object sender, KeyEventArgs e)
        {
            if (!Global.HotKeys.FindHardware.Matches(e) || _observedViewModel?.HasConnections != true)
            {
                return;
            }

            if (!_observedViewModel.IsBusy)
            {
                _observedViewModel.Search.OpenCommand.Execute(null);
            }

            e.Handled = true;
        }

        /// <summary>
        /// Queues focus and text selection for the active, visible search field.
        /// </summary>
        /// <param name="sender">The search view model.</param>
        /// <param name="e">The focus request.</param>
        private void OnHardwareSearchFocusRequested(object sender, EventArgs e)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (ReferenceEquals(sender, _observedViewModel?.Search) && HardwareSearchTextBox.IsEffectivelyVisible)
                {
                    HardwareSearchTextBox.Focus();
                    HardwareSearchTextBox.SelectAll();
                }
            }, DispatcherPriority.Input);
        }

        /// <summary>
        /// Reads the cleared query back into the search text box.
        /// </summary>
        /// <param name="sender">The search view model.</param>
        /// <param name="e">The query-clear event.</param>
        private void OnHardwareSearchQueryCleared(object sender, EventArgs e)
        {
            // Refresh the binding target even when the previous query was empty.
            BindingOperations.GetBindingExpressionBase(HardwareSearchTextBox, TextBox.TextProperty)?.UpdateTarget();
        }

        /// <summary>
        /// Handles selecting the first result, moving focus to the results and closing the search from the text box.
        /// </summary>
        /// <param name="sender">The search text box.</param>
        /// <param name="e">The key press.</param>
        private void OnSearchTextBoxKeyDown(object sender, KeyEventArgs e)
        {
            if (_observedViewModel?.Search is not { } search)
            {
                return;
            }

            if (Global.HotKeys.Accept.Matches(e))
            {
                // Apply the current text immediately through the delayed binding.
                BindingOperations.GetBindingExpressionBase(HardwareSearchTextBox, TextBox.TextProperty)?.UpdateSource();
                search.SelectFirstResultCommand.Execute(null);
                e.Handled = true;
            }
            else if (Global.HotKeys.FocusSearchResults.Matches(e))
            {
                BindingOperations.GetBindingExpressionBase(HardwareSearchTextBox, TextBox.TextProperty)?.UpdateSource();

                if (search.Results.Count > 0)
                {
                    e.Handled = true;

                    Dispatcher.UIThread.Post(() =>
                    {
                        if (search.IsOpen && HardwareSearchTextBox.IsEffectivelyVisible && search.Results.Count > 0)
                        {
                            FocusSearchResult(0);
                        }
                    }, DispatcherPriority.Background);
                }
            }
            else if (Global.HotKeys.Dismiss.Matches(e))
            {
                search.CloseCommand.Execute(null);

                HardwareSearchButton.Focus();

                e.Handled = true;
            }
        }

        /// <summary>
        /// Moves focus among result buttons or back to the search field and handles the dismiss shortcut.
        /// </summary>
        /// <param name="sender">The search result container.</param>
        /// <param name="e">The key press.</param>
        private void OnSearchResultsKeyDown(object sender, KeyEventArgs e)
        {
            if (Global.HotKeys.Dismiss.Matches(e))
            {
                _observedViewModel?.Search.CloseCommand.Execute(null);

                HardwareSearchButton.Focus();

                e.Handled = true;

                return;
            }

            if (Global.HotKeys.FocusSearchField.Matches(e))
            {
                HardwareSearchTextBox.Focus(NavigationMethod.Tab, e.KeyModifiers);
                e.Handled = true;

                return;
            }

            var moveNext = Global.HotKeys.NextResult.Matches(e);

            if (!moveNext && !Global.HotKeys.PreviousResult.Matches(e))
            {
                return;
            }

            var focusedResult = (e.Source as Control)?.DataContext as HardwareSearchResult;
            var buttons       = GetSearchResultButtons();
            var index         = Array.FindIndex(buttons, button => ReferenceEquals(button.DataContext, focusedResult));

            if (index >= 0)
            {
                // Clamp movement to the first and last result buttons.
                var nextIndex = Math.Clamp(index + (moveNext ? 1 : -1), 0, buttons.Length - 1);

                buttons[nextIndex].Focus(NavigationMethod.Directional, e.KeyModifiers);
                buttons[nextIndex].BringIntoView();

                e.Handled = true;
            }
        }

        /// <summary>
        /// Focuses and scrolls the result button at the specified index into view.
        /// </summary>
        /// <param name="index">The zero-based index in the result button list.</param>
        private void FocusSearchResult(int index)
        {
            var buttons = GetSearchResultButtons();

            if ((uint)index < (uint)buttons.Length)
            {
                buttons[index].Focus(NavigationMethod.Tab, KeyModifiers.None);
                buttons[index].BringIntoView();
            }
        }

        /// <summary>
        /// Collects the navigation buttons in the hardware search results.
        /// </summary>
        /// <returns>The navigation buttons in visual-tree order.</returns>
        private Button[] GetSearchResultButtons()
        {
            return HardwareSearchResultsList.GetVisualDescendants()
                .OfType<Button>()
                .Where(button => button.Name == HardwareSearchResultButtonName)
                .ToArray();
        }

        /// <summary>
        /// Queues a scroll and focus change for the requested node if it is selected in the grid.
        /// </summary>
        /// <param name="sender">The view model that selected the node.</param>
        /// <param name="node">The node requested for navigation.</param>
        private void OnSearchNavigationRequested(object sender, HardwareTreeNodeViewModel node)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (ReferenceEquals(HardwareDataGrid.SelectedItem, node))
                {
                    HardwareDataGrid.BringRowIntoView(HardwareDataGrid.SelectedIndex);
                    HardwareDataGrid.Focus();
                }
            }, DispatcherPriority.Background);
        }

        #endregion
    }
}
