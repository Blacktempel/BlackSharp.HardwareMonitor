// SPDX-License-Identifier: MPL-2.0

using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.MockData;
using BlackSharp.HardwareMonitor.UI.Views;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies translated resources in open windows.
    /// </summary>
    [TestClass]
    public sealed class ClientLanguageSwitchTests
    {
        #region Public

        /// <summary>
        /// Verifies that each application instance owns its shortcut bindings.
        /// </summary>
        [TestMethod]
        public async Task ClientHotKeysAreIsolatedBetweenApplicationInstances()
        {
            // Arrange
            await using var firstSession = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));
            var firstHotKeys = await firstSession.Dispatch(() => Global.HotKeys, CancellationToken.None);

            // Act
            await using var secondSession = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));
            var secondHotKeys = await secondSession.Dispatch(() => Global.HotKeys, CancellationToken.None);

            // Assert
            Assert.AreNotSame(firstHotKeys, secondHotKeys);
        }

        /// <summary>
        /// Verifies that applying a language preference updates text and accessibility labels in open windows.
        /// </summary>
        [TestMethod]
        public async Task ApplyingLanguageRefreshesResourcesInOpenWindows()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(async () =>
            {
                // Arrange
                var previousCulture = Culture.GetCurrent().Name;

                Culture.SetCurrent("en-US");

                var settings = new HardwareMonitorSettings { Language = "en-US" };
                var store    = new MockHardwareMonitorSettingsStore();

                using var model = new MainWindowViewModel(
                    null,
                    new MockApplicationThemeService(),
                    new MockSettingsDialogService(),
                    new MockHardwareExportService(),
                    new MockApplicationUpdateService(),
                    settings,
                    store,
                    store,
                    new MockHardwareMonitorFontService());

                var preferences = new SettingsWindowViewModel(model,
                    new MockApplicationRestartService(), new MockSettingsDirectoryService());

                var mainWindow     = new MainWindow     { DataContext = model };
                var settingsWindow = new SettingsWindow { DataContext = preferences };

                try
                {
                    mainWindow.Show();
                    settingsWindow.Show();
                    Dispatcher.UIThread.RunJobs();

                    var searchButton = mainWindow.FindControl<Button>("HardwareSearchButton");
                    var optionsMenu  = ((Menu)mainWindow.TitleBarMenu).Items.OfType<MenuItem>()
                        .Single(item => Equals(item.Header, LanguageResources.OptionsHeader));

                    optionsMenu.IsSubMenuOpen = true;
                    Dispatcher.UIThread.RunJobs();

                    var settingsItem = optionsMenu.Items.OfType<MenuItem>()
                        .Single(item => Equals(item.Header, LanguageResources.SettingsHeader));

                    var initialTitle  = settingsWindow.Title;
                    var initialTip    = ToolTip.GetTip(searchButton);
                    var initialName   = AutomationProperties.GetName(searchButton);

                    Assert.AreEqual(LanguageResources.SettingsWindowTitle, initialTitle);
                    Assert.AreEqual(LanguageResources.HardwareSearchToolTip, initialTip);
                    Assert.AreEqual(LanguageResources.HardwareSearchHeader, initialName);

                    // Act
                    preferences.SelectedLanguage = preferences.SupportedLanguages.Single(language => language.Name == "de-DE");
                    Dispatcher.UIThread.RunJobs();

                    var draftTitle = settingsWindow.Title;
                    var draftTip   = ToolTip.GetTip(searchButton);

                    await preferences.ApplySettingsCommand.ExecuteAsync(null);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.AreEqual(initialTitle, draftTitle);
                    Assert.AreEqual(initialTip, draftTip);
                    Assert.AreEqual("de-DE", settings.Language);
                    Assert.AreEqual(LanguageResources.SettingsApplied, preferences.StatusText);

                    Assert.IsTrue(mainWindow.IsVisible);
                    Assert.IsTrue(settingsWindow.IsVisible);

                    Assert.AreNotEqual(initialTitle, settingsWindow.Title);
                    Assert.AreNotEqual(initialTip, ToolTip.GetTip(searchButton));
                    Assert.AreNotEqual(initialName, AutomationProperties.GetName(searchButton));

                    Assert.AreEqual(LanguageResources.SettingsWindowTitle, settingsWindow.Title);
                    Assert.AreEqual(LanguageResources.HardwareSearchToolTip, ToolTip.GetTip(searchButton));
                    Assert.AreEqual(LanguageResources.HardwareSearchHeader, AutomationProperties.GetName(searchButton));
                    Assert.AreEqual(LanguageResources.OptionsHeader, optionsMenu.Header);
                    Assert.AreEqual(LanguageResources.SettingsHeader, settingsItem.Header);
                }
                finally
                {
                    settingsWindow.Close();
                    mainWindow.Close();

                    Culture.SetCurrent(previousCulture);
                }

                return true;
            }, CancellationToken.None);
        }

        #endregion
    }
}
