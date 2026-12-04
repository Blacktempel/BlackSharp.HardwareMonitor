// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using System.Globalization;

namespace BlackSharp.HardwareMonitor.UI.Converters
{
    /// <summary>
    /// Resolves hardware categories to shared vector images.
    /// </summary>
    public sealed class HardwareIconImageConverter : IValueConverter
    {
        #region Fields

        /// <summary>
        /// Maps hardware categories to image resource keys.
        /// </summary>
        private static readonly IReadOnlyDictionary<HardwareKind, string> s_imageKeys =
            new Dictionary<HardwareKind, string>
            {
                { HardwareKind.ACPI               , "ACPIHardwareIcon"                },
                { HardwareKind.AuxiliaryController, "AuxiliaryControllerHardwareIcon" },
                { HardwareKind.SuperIO            , "SuperIOHardwareIcon"             },
                { HardwareKind.CPU                , "CPUHardwareIcon"                 },
                { HardwareKind.GPU                , "GPUHardwareIcon"                 },
                { HardwareKind.Memory             , "MemoryHardwareIcon"              },
                { HardwareKind.Storage            , "StorageHardwareIcon"             },
                { HardwareKind.PSU                , "PSUHardwareIcon"                 },
                { HardwareKind.Network            , "NetworkHardwareIcon"             },
                { HardwareKind.Display            , "DisplayHardwareIcon"             },
                { HardwareKind.Battery            , "BatteryHardwareIcon"             },
                { HardwareKind.Cooling            , "CoolingHardwareIcon"             },
                { HardwareKind.EmbeddedController , "EmbeddedControllerHardwareIcon"  },
                { HardwareKind.PowerMonitor       , "PowerMonitorHardwareIcon"        },
                { HardwareKind.Firmware           , "FirmwareHardwareIcon"            },
                { HardwareKind.UPS                , "UPSHardwareIcon"                 },
                { HardwareKind.Chipset            , "SuperIOHardwareIcon"             },
                { HardwareKind.Other              , "OtherHardwareIcon"               },
            };

        #endregion

        #region Public

        /// <inheritdoc/>
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is HardwareKind hardwareKind
             && s_imageKeys.TryGetValue(hardwareKind, out var resourceKey)
             && Application.Current?.TryGetResource(resourceKey, null, out var resource) == true
             && resource is IImage image)
            {
                return image;
            }

            return null;
        }

        /// <inheritdoc/>
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            return AvaloniaProperty.UnsetValue;
        }

        #endregion
    }
}
