// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.UI.Avalonia.Controller;
using System.ComponentModel;

namespace BlackSharp.HardwareMonitor.UI.Views
{
    /// <summary>
    /// Displays pinned sensor readings in an independent desktop overlay.
    /// </summary>
    public sealed partial class OnScreenDisplayWindow : Window
    {
        #region Constructor

        /// <summary>
        /// Creates the on-screen display window.
        /// </summary>
        public OnScreenDisplayWindow()
        {
            InitializeComponent();

            if (!Design.IsDesignMode)
            {
                _clickThroughController = new WindowClickThroughController(this);

                _resizeSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
                _resizeSaveTimer.Tick += OnResizeSaveTimerTick;

                Opened  += OnOpened;
                Closing += OnClosing;
                Closed  += OnClosed;

                SizeChanged        += OnSizeChanged;
                DataContextChanged += OnDataContextChanged;
            }
        }

        #endregion

        #region Fields

        /// <summary>
        /// Applies pointer pass-through to the native desktop window.
        /// </summary>
        private readonly WindowClickThroughController _clickThroughController;

        /// <summary>
        /// Saves the resized width after pointer movement settles.
        /// </summary>
        private readonly DispatcherTimer _resizeSaveTimer;

        /// <summary>
        /// Tracks the display settings currently bound to this window.
        /// </summary>
        private OnScreenDisplayViewModel _observedViewModel;

        /// <summary>
        /// Distinguishes application shutdown from a direct close of the display window.
        /// </summary>
        private bool _closingForApplicationExit;

        #endregion

        #region Public

        /// <summary>
        /// Closes the display as part of application shutdown.
        /// </summary>
        public void CloseForApplicationExit()
        {
            _closingForApplicationExit = true;

            Close();
        }

        #endregion

        #region Private

        /// <summary>
        /// Starts a window move from display content outside interactive controls.
        /// </summary>
        /// <param name="sender">The display surface.</param>
        /// <param name="e">The pointer event.</param>
        private void OnDisplayPointerPressed(object sender, PointerPressedEventArgs e)
        {
            var point = e.GetCurrentPoint(this);

            if (!point.Properties.IsLeftButtonPressed || point.Position.X >= Bounds.Width - 8)
            {
                return;
            }

            if (e.Source is Visual visual
             && (visual is Button or ScrollBar or Thumb
              || visual.GetVisualAncestors().Any(item => item is Button or ScrollBar or Thumb)))
            {
                return;
            }

            BeginMoveDrag(e);
        }

        /// <summary>
        /// Starts resizing the display from its right edge.
        /// </summary>
        /// <param name="sender">The resize handle.</param>
        /// <param name="e">The pointer event.</param>
        private void OnResizePointerPressed(object sender, PointerPressedEventArgs e)
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                BeginResizeDrag(WindowEdge.East, e);
                e.Handled = true;
            }
        }

        /// <summary>
        /// Restarts delayed width persistence after a native window resize.
        /// </summary>
        /// <param name="sender">The display window.</param>
        /// <param name="e">The size change.</param>
        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            _resizeSaveTimer.Stop();
            _resizeSaveTimer.Start();
        }

        /// <summary>
        /// Persists the latest width after resizing settles.
        /// </summary>
        /// <param name="sender">The delay timer.</param>
        /// <param name="e">The timer event.</param>
        private void OnResizeSaveTimerTick(object sender, EventArgs e)
        {
            _resizeSaveTimer.Stop();

            SaveCurrentWidth();
        }

        /// <summary>
        /// Persists the current native display width.
        /// </summary>
        private void SaveCurrentWidth()
        {
            if (_observedViewModel != null && Bounds.Width > 0)
            {
                _observedViewModel.Width = Bounds.Width;
            }
        }

        /// <summary>
        /// Applies the saved position and pointer-input mode after the native window opens.
        /// </summary>
        /// <param name="sender">The display window.</param>
        /// <param name="e">The opening event.</param>
        private void OnOpened(object sender, EventArgs e)
        {
            if (_observedViewModel?.PositionX is int x && _observedViewModel.PositionY is int y)
            {
                Position = new PixelPoint(x, y);
            }

            ApplyClickThrough();
        }

        /// <summary>
        /// Saves the display location before the window closes.
        /// </summary>
        /// <param name="sender">The display window.</param>
        /// <param name="e">The closing event.</param>
        private void OnClosing(object sender, WindowClosingEventArgs e)
        {
            _resizeSaveTimer?.Stop();

            SaveCurrentWidth();
            _observedViewModel?.SavePosition(Position.X, Position.Y);
        }

        /// <summary>
        /// Releases native input state and display subscriptions.
        /// </summary>
        /// <param name="sender">The display window.</param>
        /// <param name="e">The close event.</param>
        private void OnClosed(object sender, EventArgs e)
        {
            if (_observedViewModel != null)
            {
                _observedViewModel.PropertyChanged -= OnViewModelPropertyChanged;

                if (!_closingForApplicationExit && _observedViewModel.IsVisible)
                {
                    var viewModel = _observedViewModel;
                    Dispatcher.UIThread.Post(() => viewModel.IsEnabled = false);
                }

                _observedViewModel = null;
            }

            _clickThroughController?.Dispose();
            _resizeSaveTimer?.Stop();

            if (_resizeSaveTimer != null)
            {
                _resizeSaveTimer.Tick -= OnResizeSaveTimerTick;
            }

            Opened  -= OnOpened;
            Closing -= OnClosing;
            Closed  -= OnClosed;

            SizeChanged        -= OnSizeChanged;
            DataContextChanged -= OnDataContextChanged;
        }

        /// <summary>
        /// Observes the display settings bound to this window.
        /// </summary>
        /// <param name="sender">The display window.</param>
        /// <param name="e">The data-context change.</param>
        private void OnDataContextChanged(object sender, EventArgs e)
        {
            if (_observedViewModel != null)
            {
                _observedViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            }

            _observedViewModel = DataContext as OnScreenDisplayViewModel;

            if (_observedViewModel != null)
            {
                _observedViewModel.PropertyChanged += OnViewModelPropertyChanged;
            }
        }

        /// <summary>
        /// Applies pointer-input changes requested by the display settings.
        /// </summary>
        /// <param name="sender">The display view model.</param>
        /// <param name="e">The changed property.</param>
        private void OnViewModelPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(OnScreenDisplayViewModel.ClickThrough))
            {
                ApplyClickThrough();
            }
        }

        /// <summary>
        /// Synchronizes the native input region with the display settings.
        /// </summary>
        private void ApplyClickThrough()
        {
            if (_observedViewModel?.ClickThrough != true || _clickThroughController == null)
            {
                _clickThroughController?.TrySetEnabled(false);

                return;
            }

            if (!_clickThroughController.TrySetEnabled(true))
            {
                _observedViewModel.ClickThrough = false;
            }
        }

        #endregion
    }
}
