// SPDX-License-Identifier: MPL-2.0

using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.Tests;
using BlackSharp.HardwareMonitor.UI.MockData;
using BlackSharp.HardwareMonitor.UI.Views;
using System.Collections.Concurrent;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies translated resources in open windows.
    /// </summary>
    /// <remarks>
    /// Language changes update shared resource cultures and process defaults.
    /// </remarks>
    [TestClass]
    [DoNotParallelize]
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
        /// Verifies that a worker queues the language refresh on the UI thread.
        /// </summary>
        /// <param name="disposeBeforeDispatch">Whether to dispose the model with the refresh still queued.</param>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task BackgroundLanguageChangeRefreshesOnlyRegisteredModelsOnTheUIThread(bool disposeBeforeDispatch)
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(async () =>
            {
                // Arrange
                using var culture = new TestCultureScope();
                Culture.SetCurrent("en-US");

                var context  = new QueuedLocalizationContext();
                var settings = new HardwareMonitorSettings { Language = "en-US" };

                using var model = CreateMainWindowViewModel(settings, context);

                int uiThreadID      = Environment.CurrentManagedThreadId;
                int refreshThreadID = 0;

                model.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName == nameof(MainWindowViewModel.BusyMessage))
                    {
                        Volatile.Write(ref refreshThreadID, Environment.CurrentManagedThreadId);
                    }
                };

                // Act
                // Yield the dispatcher to await the worker.
                await Task.Run(() => Culture.SetCurrent("de-DE"));

                // Assert
                Assert.AreEqual(0, Volatile.Read(ref refreshThreadID));
                Assert.IsTrue(context.HasPendingWork);

                // Act
                if (disposeBeforeDispatch)
                {
                    model.Dispose();
                }

                context.RunPending();

                // Assert
                Assert.AreEqual(disposeBeforeDispatch ? 0 : uiThreadID, Volatile.Read(ref refreshThreadID));

                return true;
            }, CancellationToken.None);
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
                using var culture = new TestCultureScope();

                Culture.SetCurrent("en-US");

                var settings    = new HardwareMonitorSettings { Language = "en-US" };
                using var model = CreateMainWindowViewModel(settings);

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
                }

                return true;
            }, CancellationToken.None);
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a main window model with test implementations of the client services.
        /// </summary>
        /// <param name="settings">The initial client preferences.</param>
        /// <param name="context">The synchronization context captured by the model, or <see langword="null"/> to keep the current context.</param>
        /// <returns>The main window model.</returns>
        private static MainWindowViewModel CreateMainWindowViewModel(HardwareMonitorSettings settings, SynchronizationContext context = null)
        {
            var store           = new MockHardwareMonitorSettingsStore();
            var previousContext = SynchronizationContext.Current;

            try
            {
                if (context != null)
                {
                    SynchronizationContext.SetSynchronizationContext(context);
                }

                return new MainWindowViewModel(
                    null,
                    new MockApplicationThemeService(),
                    new MockSettingsDialogService(),
                    new MockHardwareExportService(),
                    new MockApplicationUpdateService(),
                    settings,
                    store,
                    store,
                    new MockHardwareMonitorFontService());
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previousContext);
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Retains posted callbacks for an explicit dispatch step.
        /// </summary>
        private sealed class QueuedLocalizationContext : SynchronizationContext
        {
            #region Fields

            /// <summary>
            /// Stores callbacks waiting to be dispatched.
            /// </summary>
            private readonly ConcurrentQueue<DispatchEntry> _pending = new();

            #endregion

            #region Properties

            /// <summary>
            /// Gets whether the queue contains a posted callback.
            /// </summary>
            internal bool HasPendingWork => !_pending.IsEmpty;

            #endregion

            #region Public

            /// <inheritdoc/>
            public override void Post(SendOrPostCallback d, object state)
            {
                _pending.Enqueue(new DispatchEntry(d, state));
            }

            /// <summary>
            /// Rejects synchronous dispatch in the test context.
            /// </summary>
            /// <param name="d">The requested callback.</param>
            /// <param name="state">The requested callback state.</param>
            /// <exception cref="InvalidOperationException">A synchronous dispatch was requested.</exception>
            public override void Send(SendOrPostCallback d, object state)
            {
                throw new InvalidOperationException("Language changes must post their refresh to the UI context.");
            }

            #endregion

            #region Internal

            /// <summary>
            /// Invokes the queued callbacks on the calling thread.
            /// </summary>
            internal void RunPending()
            {
                // Run each callback with the state captured by its post.
                while (_pending.TryDequeue(out var entry))
                {
                    entry.Callback(entry.State);
                }
            }

            #endregion

            #region Nested Types

            /// <summary>
            /// Stores a posted callback and its state.
            /// </summary>
            /// <param name="Callback">The posted callback.</param>
            /// <param name="State">The state passed to the callback.</param>
            private sealed record DispatchEntry(SendOrPostCallback Callback, object State);

            #endregion
        }

        #endregion
    }
}
