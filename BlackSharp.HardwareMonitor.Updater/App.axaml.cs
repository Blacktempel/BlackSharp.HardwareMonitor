// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using BlackSharp.HardwareMonitor.Updater.ViewModels;
using BlackSharp.HardwareMonitor.Updater.Views;

namespace BlackSharp.HardwareMonitor.Updater
{
    /// <summary>
    /// Provides the app implementation used by the hardware monitoring system.
    /// </summary>
    public sealed partial class App : Application
    {
        #region Public

        /// <inheritdoc/>
        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);

            if (Design.IsDesignMode)
            {
                RequestedThemeVariant = ThemeVariant.Dark;
            }
        }

        /// <inheritdoc/>
        public override void OnFrameworkInitializationCompleted()
        {
            if (Design.IsDesignMode)
            {
                base.OnFrameworkInitializationCompleted();

                return;
            }

            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                var viewModel = new UpdaterWindowViewModel(desktop.Args);

                var window = new UpdaterWindow
                {
                    DataContext = viewModel,
                };

                viewModel.CloseRequested += (_, _) => desktop.Shutdown(1);
                window.Opened += async (_, _) =>
                {
                    if (await viewModel.StartAsync() is int exitCode)
                    {
                        desktop.Shutdown(exitCode);
                    }
                };

                desktop.MainWindow = window;
            }

            base.OnFrameworkInitializationCompleted();
        }

        #endregion
    }
}
