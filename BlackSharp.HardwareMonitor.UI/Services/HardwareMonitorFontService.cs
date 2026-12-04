// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.MVVM.ComponentModel;
using BlackSharp.UI.Avalonia.Global;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Provides the hardware monitor font service implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class HardwareMonitorFontService :
        ViewModelBase,
        IHardwareMonitorFontService
    {
        #region Properties

        /// <inheritdoc/>
        public string GlobalFontFamily
        {
            get => GlobalFontSettings.Current.FontFamily.Name;
            set
            {
                GlobalFontSettings.Current.FontFamily  = GlobalFontSettings.ResolveFontFamily(value);
                GlobalResourceManager.GlobalFontFamily = GlobalFontSettings.Current.FontFamily;

                NotifyAllPropertyChanged();
            }
        }

        /// <inheritdoc/>
        public double GlobalFontSize
        {
            get => GlobalFontSettings.Current.FontSize;
            set
            {
                GlobalFontSettings.Current.FontSize  = value;
                GlobalResourceManager.GlobalFontSize = GlobalFontSettings.Current.FontSize;

                NotifyAllPropertyChanged();
            }
        }

        #endregion

        #region Public

        /// <inheritdoc/>
        public IReadOnlyList<string> GetSystemFontFamilies()
        {
            return GlobalFontSettings.GetSystemFontFamilies();
        }

        #endregion
    }
}
