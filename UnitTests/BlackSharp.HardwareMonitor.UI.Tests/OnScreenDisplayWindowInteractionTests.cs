// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.MockData;
using BlackSharp.HardwareMonitor.UI.Services;
using BlackSharp.HardwareMonitor.UI.Views;
using BlackSharp.UI.Avalonia.Controls;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies the lifecycle of the overlay and its modal settings dialog.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class OnScreenDisplayWindowInteractionTests
    {
        #region Public

        /// <summary>
        /// Checks that repeated requests reuse the open display settings dialog.
        /// A closed dialog can be reopened. Disposing the service closes the dialog it owns.
        /// </summary>
        [TestMethod]
        public async Task SettingsKeepsOneModalDialogAndReleasesItOnClose()
        {
            // Arrange
            await using var renderer = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await renderer.Dispatch(() =>
            {
                // Arrange
                var owner = new Window();
                using var service = new AvaloniaOnScreenDisplaySettingsDialogService(owner);
                using var display = new OnScreenDisplayViewModel(new(), new HardwareMonitorSettings(), new MockHardwareMonitorSettingsStore(), service);

                try
                {
                    owner.Show();
                    Dispatcher.UIThread.RunJobs();

                    // Act
                    display.OpenSettingsCommand.Execute(null);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    var first = owner.OwnedWindows.OfType<OnScreenDisplaySettingsWindow>().Single();
                    Assert.IsTrue(first.IsVisible);

                    var layout = (SettingsLayout)first.Content;
                    var tabStrip = layout.GetVisualDescendants().OfType<ItemsPresenter>()
                        .Single(presenter => presenter.Name == "PART_ItemsPresenter" && ReferenceEquals(presenter.TemplatedParent, layout));

                    var panel = layout.GetVisualDescendants().OfType<SettingsCategoryPanel>().Single();
                    var list = panel.GetVisualDescendants().OfType<ListBox>().Single();

                    var toggle = panel.GetVisualDescendants().OfType<ToggleButton>()
                        .Single(button => button.Name == "PART_CategoryToggle");

                    var viewModel = (OnScreenDisplaySettingsWindowViewModel)first.DataContext;
                    Assert.IsFalse(tabStrip.IsEffectivelyVisible);
                    Assert.AreSame(viewModel.SaveCommand, layout.SaveButtonCommand);
                    Assert.AreSame(viewModel.CancelCommand, layout.CloseButtonCommand);

                    // Switch categories through the shared list, then collapse it.
                    list.SelectedItem = viewModel.Categories[1];
                    Dispatcher.UIThread.RunJobs();
                    first.UpdateLayout();

                    var point = toggle.TranslatePoint(new Point(toggle.Bounds.Width / 2, toggle.Bounds.Height / 2), first);

                    Assert.IsNotNull(point);
                    first.MouseDown(point.Value, MouseButton.Left, RawInputModifiers.None);
                    first.MouseUp(point.Value, MouseButton.Left, RawInputModifiers.None);

                    Dispatcher.UIThread.RunJobs();

                    // Verify the selected window settings remain active when the list is hidden.
                    Assert.IsFalse(list.IsEffectivelyVisible);
                    Assert.IsTrue(viewModel.IsWindowCategorySelected);
                    Assert.AreSame(viewModel.SelectedCategory, panel.SelectedCategory);

                    // Act
                    display.OpenSettingsCommand.Execute(null);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.AreSame(first, owner.OwnedWindows.Single());

                    // Act
                    first.Close();
                    display.OpenSettingsCommand.Execute(null);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    var second = owner.OwnedWindows.OfType<OnScreenDisplaySettingsWindow>().Single();
                    Assert.AreNotSame(first, second);
                    Assert.IsTrue(second.IsVisible);

                    // Act
                    service.Dispose();
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsFalse(second.IsVisible);
                    Assert.IsEmpty(owner.OwnedWindows);
                    Assert.ThrowsExactly<ObjectDisposedException>(() => service.Show(display));
                }
                finally
                {
                    owner.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Checks that both kinds of overlay closure save the window position and width.
        /// A direct close disables the overlay, whereas application exit leaves it enabled.
        /// </summary>
        /// <param name="applicationExit">Whether the window is closing as part of exiting the application.</param>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task OverlayPersistsGeometryAndKeepsItsEnablementOnApplicationExit(bool applicationExit)
        {
            // Arrange
            await using var renderer = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await renderer.Dispatch(async () =>
            {
                // Arrange
                const double resizedWidth = 410;
                var initialPosition       = new PixelPoint(80, 90);
                var movedPosition         = new PixelPoint(110, 150);
                var settings = new HardwareMonitorSettings
                {
                    OnScreenDisplay = new OnScreenDisplaySettings
                    {
                        IsEnabled = true,
                        PositionX = initialPosition.X,
                        PositionY = initialPosition.Y,
                    },
                };
                using var display = new OnScreenDisplayViewModel(new(), settings, new MockHardwareMonitorSettingsStore());
                var overlay = new OnScreenDisplayWindow { DataContext = display };
                var resized = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

                display.PropertyChanged += (_, e) =>
                {
                    if (e.PropertyName == nameof(display.Width) && display.Width == resizedWidth)
                    {
                        resized.TrySetResult();
                    }
                };

                try
                {
                    overlay.Show();
                    Dispatcher.UIThread.RunJobs();
                    Assert.AreEqual(initialPosition, overlay.Position);

                    // The headless window has no native input region to modify.
                    var platformHandle = overlay.TryGetPlatformHandle();
                    Assert.IsFalse(platformHandle?.HandleDescriptor is "HWND" or "XID");

                    // Act
                    display.ClickThrough = true;
                    overlay.Width        = resizedWidth;
                    overlay.Position     = movedPosition;
                    await resized.Task.WaitAsync(TimeSpan.FromSeconds(8));

                    if (applicationExit)
                    {
                        overlay.CloseForApplicationExit();
                    }
                    else
                    {
                        overlay.Close();
                    }

                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsFalse(display.ClickThrough);
                    Assert.AreEqual(resizedWidth, settings.OnScreenDisplay.Width);
                    Assert.AreEqual(movedPosition.X, settings.OnScreenDisplay.PositionX);
                    Assert.AreEqual(movedPosition.Y, settings.OnScreenDisplay.PositionY);
                    Assert.AreEqual(applicationExit, settings.OnScreenDisplay.IsEnabled);
                    Assert.IsFalse(overlay.IsVisible);
                }
                finally
                {
                    overlay.Close();
                }
            }, CancellationToken.None);
        }

        #endregion
    }
}
