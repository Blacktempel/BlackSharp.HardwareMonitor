// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.Input;
using BlackSharp.HardwareMonitor.UI.MockData;
using BlackSharp.HardwareMonitor.UI.Services;
using BlackSharp.HardwareMonitor.UI.Views;
using BlackSharp.UI.Avalonia.Controls;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies user interactions in the client settings window.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class SettingsWindowInteractionTests
    {
        #region Public

        /// <summary>
        /// Verifies that the shortcut page shows the shortcut groups. Escape requests that settings close.
        /// </summary>
        [TestMethod]
        public async Task ShortcutOverviewDisplaysGesturesAndEscapeDismissesTheSettings()
        {
            // Arrange
            await using var renderer = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await renderer.Dispatch(() =>
            {
                // Arrange
                var model = new SettingsWindowViewModel(HardwareMonitorDesignData.MainWindow,
                    new MockApplicationRestartService(), new MockSettingsDirectoryService());

                var window = new SettingsWindow { DataContext = model };
                int closeRequests = 0;
                model.CloseRequested += (_, _) => ++closeRequests;

                try
                {
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var categories = window.GetVisualDescendants().OfType<ListBox>()
                        .Single(list => ReferenceEquals(list.ItemsSource, model.GeneralSettingsCategories));
                    var category = model.GeneralSettingsCategories.Single(item => item.Value == GeneralSettingsCategory.HotKeys);

                    // Act
                    categories.SelectedItem = category;
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    var gestures = window.GetVisualDescendants().OfType<HotKeyTextBox>()
                        .Where(box => box.IsEffectivelyVisible).ToArray();

                    Assert.IsGreaterThan(1, gestures.Length);
                    Assert.IsTrue(gestures.All(box => !box.Focusable && !box.IsHitTestVisible));

                    var tabAction = Global.HotKeys.Groups.SelectMany(group => group.Items)
                        .Single(item => item.Action == LanguageResources.HotKeysNextTab);

                    var tabGesture = tabAction.Shortcuts.Single().DisplayText;

                    Assert.IsTrue(gestures.Any(box => box.DataContext is ClientHotKeyGesture shortcut && shortcut.DisplayText == tabGesture));
                    Assert.IsTrue(window.GetVisualDescendants().OfType<TextBlock>()
                        .Any(text => text.IsEffectivelyVisible && text.Text == LanguageResources.HotKeysReadOnlyDescription));

                    // Act
                    categories.Focus();
                    window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.AreEqual(1, closeRequests);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that collapsing the categories keeps the selected page.
        /// The shared footer uses the application's font metrics and retains its commands.
        /// </summary>
        [TestMethod]
        public async Task SharedSettingsLayoutKeepsTheSelectedCategoryAndFooterCommands()
        {
            // Arrange
            await using var renderer = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await renderer.Dispatch(() =>
            {
                // Arrange
                var model = new SettingsWindowViewModel(HardwareMonitorDesignData.MainWindow,
                    new MockApplicationRestartService(), new MockSettingsDirectoryService());

                var window = new SettingsWindow { DataContext = model };

                try
                {
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var layout = (SettingsLayout)window.Content;
                    var panel = layout.GetVisualDescendants().OfType<SettingsCategoryPanel>().Single();

                    var categories = panel.GetVisualDescendants().OfType<ListBox>()
                        .Single(list => ReferenceEquals(list.ItemsSource, model.GeneralSettingsCategories));
                    var toggle = panel.GetVisualDescendants().OfType<ToggleButton>()
                        .Single(button => button.Name == "PART_CategoryToggle");

                    var category = model.GeneralSettingsCategories.Single(item => item.Value == GeneralSettingsCategory.HotKeys);
                    categories.SelectedItem = category;
                    Dispatcher.UIThread.RunJobs();

                    var saveButton = layout.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PART_SaveButton");

                    // Act
                    var toggleCenter = new Point(toggle.Bounds.Width / 2D, toggle.Bounds.Height / 2D);
                    var point = toggle.TranslatePoint(toggleCenter, window);
                    Assert.IsNotNull(point);

                    window.MouseDown(point.Value, MouseButton.Left, RawInputModifiers.None);
                    window.MouseUp(point.Value, MouseButton.Left, RawInputModifiers.None);

                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsFalse(panel.IsCategoryPaneExpanded);
                    Assert.IsFalse(categories.IsEffectivelyVisible);

                    Assert.AreSame(category, panel.SelectedCategory);
                    Assert.AreSame(category, model.SelectedGeneralSettingsCategory);

                    Assert.IsTrue(model.IsHotKeysCategorySelected);

                    Assert.AreSame(model.SaveSettingsCommand, saveButton.Command);
                    Assert.AreSame(model.ApplySettingsCommand, layout.ApplyButtonCommand);
                    Assert.AreSame(model.RevertSettingsCommand, layout.RevertButtonCommand);
                    Assert.AreSame(model.CloseSettingsCommand, layout.CloseButtonCommand);

                    var fontSize = Global.FontManager.GlobalFontSize;

                    Assert.AreEqual(fontSize, saveButton.FontSize);
                    Assert.AreEqual(8D * fontSize / 12D, saveButton.Padding.Left, 0.01D);
                    Assert.AreEqual(LanguageResources.ToggleSettingsCategories, AutomationProperties.GetName(toggle));
                    Assert.AreEqual(18D, toggle.Width);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that a failed modal open does not retain an unusable settings window.
        /// </summary>
        [TestMethod]
        public async Task SettingsDialogCanOpenAfterItsOwnerBecomesVisible()
        {
            // Arrange
            var configuration = Directory.CreateTempSubdirectory();

            try
            {
                await using var renderer = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

                await renderer.Dispatch(() =>
                {
                    // Arrange
                    var owner = new Window();
                    var model = HardwareMonitorDesignData.MainWindow;
                    using var service = new AvaloniaSettingsDialogService(owner, configuration.FullName);

                    try
                    {
                        Assert.ThrowsExactly<InvalidOperationException>(() => service.Show(model));

                        // Act
                        owner.Show();
                        service.Show(model);
                        Dispatcher.UIThread.RunJobs();

                        // Assert
                        var dialog = owner.OwnedWindows.OfType<SettingsWindow>().Single();
                        Assert.IsTrue(dialog.IsVisible);

                        // Act
                        service.Show(model);
                        Dispatcher.UIThread.RunJobs();

                        // Assert
                        Assert.AreSame(dialog, owner.OwnedWindows.Single());

                        // Act
                        service.Dispose();

                        // Assert
                        Assert.IsFalse(dialog.IsVisible);
                        Assert.IsEmpty(owner.OwnedWindows);
                    }
                    finally
                    {
                        owner.Close();
                    }
                }, CancellationToken.None);
            }
            finally
            {
                configuration.Delete();
            }
        }

        #endregion
    }
}
