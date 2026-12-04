// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BlackSharp.HardwareMonitor.Updater.ViewModels;
using BlackSharp.HardwareMonitor.Updater.Views;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.CommandLine;

namespace BlackSharp.HardwareMonitor.Updater.Tests
{
    /// <summary>
    /// Verifies the updater window's controls on the headless platform.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class UpdaterDesktopTests
    {
        #region Public

        /// <summary>
        /// Verifies that a failed local update displays its error and closes the desktop lifetime with exit code one.
        /// </summary>
        [TestMethod]
        public async Task FailedLocalUpdateDisplaysTheErrorAndCloseCommand()
        {
            // Arrange
            var exitCode = await Task.Run(() =>
            {
                // Arrange
                using var desktop = new ClassicDesktopStyleApplicationLifetime
                {
                    Args = [UpdateCommandLine.StartSelfUpdateArg],
                };
                Program.BuildAvaloniaApp()
                    .UseHeadless(new AvaloniaHeadlessPlatformOptions())
                    .SetupWithLifetime(desktop);

                var exit = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
                desktop.Exit += (_, args) => exit.TrySetResult(args.ApplicationExitCode);
                var view      = (UpdaterWindow)desktop.MainWindow;
                var viewModel = (UpdaterWindowViewModel)view.DataContext;

                try
                {
                    view.Show();
                    Dispatcher.UIThread.RunJobs();

                    view.RequestedThemeVariant = ThemeVariant.Dark;
                    Dispatcher.UIThread.RunJobs();
                    var darkIcon = view.Icon;
                    var darkLogo = view.GetVisualDescendants().OfType<Image>().Single(image => image.Source is Bitmap).Source;

                    view.RequestedThemeVariant = ThemeVariant.Light;
                    Dispatcher.UIThread.RunJobs();
                    var lightLogo = view.GetVisualDescendants().OfType<Image>().Single(image => image.Source is Bitmap).Source;

                    var buttons = view.GetVisualDescendants().OfType<Button>().Where(button => button.Command != null).ToArray();
                    var close   = buttons.Single(button => ReferenceEquals(viewModel.CloseCommand, button.Command));
                    var cancel  = buttons.Single(button => ReferenceEquals(viewModel.CancelCommand, button.Command));

                    // Assert
                    Assert.IsTrue(close.IsEffectivelyVisible);
                    Assert.IsFalse(cancel.IsEffectivelyVisible);
                    Assert.IsNotNull(darkIcon);
                    Assert.IsNotNull(view.Icon);
                    Assert.AreNotSame(darkLogo, lightLogo);
                    StringAssert.Contains(viewModel.StatusText, "Update source directory was not provided.");
                    Assert.IsTrue(view.GetVisualDescendants().OfType<TextBlock>().Any(text => text.Text == viewModel.StatusText));

                    // Act
                    close.Command.Execute(close.CommandParameter);
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.IsTrue(exit.Task.IsCompletedSuccessfully);
                    Assert.IsFalse(view.IsVisible);

                    return exit.Task.Result;
                }
                finally
                {
                    view.Close();
                }
            });

            // Assert
            Assert.AreEqual(1, exitCode);
        }

        #endregion
    }
}
