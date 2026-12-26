// SPDX-License-Identifier: MPL-2.0

using Avalonia.Headless;
using BlackSharp.HardwareMonitor.MVVM.Enums;
using BlackSharp.HardwareMonitor.MVVM.ViewModels;
using BlackSharp.HardwareMonitor.UI.MockData;
using BlackSharp.HardwareMonitor.UI.Services;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using SkiaSharp;

namespace BlackSharp.HardwareMonitor.UI.Tests.Services
{
    /// <summary>
    /// Verifies the exported screenshot's size, visible rows and theme.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class SensorScreenshotRendererTests
    {
        #region Public

        /// <summary>
        /// Verifies a multi-band light export and a dark export with no entries.
        /// </summary>
        [TestMethod]
        public async Task RenderPreservesVisibleRowsAndAppliesTheRequestedTheme()
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(ScreenshotTestApplication));

            // Act and assert
            await session.Dispatch(VerifyLightAndDarkExports, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that pre-cancellation leaves the destination untouched.
        /// </summary>
        [TestMethod]
        public void CanceledRenderDoesNotWriteAPartialImage()
        {
            // Arrange
            using var output = new MemoryStream();
            using var cancellation = new CancellationTokenSource();
            cancellation.Cancel();

            // Act and assert
            Assert.ThrowsExactly<OperationCanceledException>(() =>
                SensorScreenshotRenderer.Render(Array.Empty<HardwareTreeNodeViewModel>(), output, default, cancellation.Token));

            Assert.AreEqual(0L, output.Length);
        }

        #endregion

        #region Private

        /// <summary>
        /// Verifies the rendered output for a populated light export and an empty dark export.
        /// </summary>
        private static void VerifyLightAndDarkExports()
        {
            // Arrange
            var client  = new MockHardwareMonitorClient(null, "Test", string.Empty, HardwareMonitorAccessRole.User);
            var devices = Enumerable.Range(0, 50)
                .Select(index => new HardwareModel
                {
                    HardwareID   = $"test-{index}",
                    HardwareKind = index < 2 ? HardwareKind.CPU : HardwareKind.GPU,
                    Name         = $"Test {index}",
                })
                .ToArray();

            HardwareTreeNodeViewModel[] nodes =
            [
                HardwareTreeNodeViewModel.CreateHardwareNode(
                    new HardwareModel { HardwareID = "motherboard", Name = "Motherboard", SubHardware = devices },
                    client,
                    TemperatureUnit.Celsius),
                HardwareTreeNodeViewModel.CreateHardwareNode(
                    new HardwareModel { HardwareID = "SMBIOS", Name = "SMBIOS", SubHardware = devices },
                    client,
                    TemperatureUnit.Celsius),
            ];

            var lightOptions = new SensorScreenshotRenderOptions(799, 2.0, string.Empty, false, false);
            var darkOptions  = new SensorScreenshotRenderOptions(0, double.NaN, "Inter", true);
            var cpuOptions   = new SensorScreenshotRenderOptions(799, 2.0, string.Empty, false, false, [HardwareKind.CPU]);

            using var lightOutput = new MemoryStream();
            using var darkOutput  = new MemoryStream();
            using var cpuOutput   = new MemoryStream();

            // Act
            SensorScreenshotRenderer.Render(nodes, lightOutput, lightOptions);
            SensorScreenshotRenderer.Render(Array.Empty<HardwareTreeNodeViewModel>(), darkOutput, darkOptions);
            SensorScreenshotRenderer.Render(nodes, cpuOutput, cpuOptions);

            // Assert
            using var lightImage = SKBitmap.Decode(lightOutput.ToArray());
            using var darkImage  = SKBitmap.Decode(darkOutput.ToArray());
            using var cpuImage   = SKBitmap.Decode(cpuOutput.ToArray());

            Assert.AreEqual(136 + 2 * 22, cpuImage.Height);

            Assert.IsNotNull(lightImage);
            Assert.AreEqual(1000, lightImage.Width);
            Assert.AreEqual(136 + 51 * 22, lightImage.Height);
            Assert.AreEqual(new SKColor(250, 250, 250), lightImage.GetPixel(0, lightImage.Height - 1));
            Assert.AreEqual(new SKColor(211, 211, 211), lightImage.GetPixel(24, lightImage.Height - 21));

            Assert.IsNotNull(darkImage);
            Assert.AreEqual(1400, darkImage.Width);
            Assert.AreEqual(158, darkImage.Height);
            Assert.AreEqual(new SKColor(26, 26, 26), darkImage.GetPixel(0, 0));
            Assert.AreEqual(new SKColor(38, 38, 38), darkImage.GetPixel(25, 90));
        }

        #endregion
    }
}
