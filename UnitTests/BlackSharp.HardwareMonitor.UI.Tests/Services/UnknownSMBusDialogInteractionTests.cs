// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input.Platform;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.UI.Services;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.MVVM.Dialogs.Enums;
using BlackSharp.UI.Avalonia.Windows.Dialogs;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Tests.Services
{
    /// <summary>
    /// Checks the SMBus prompt with a simulated URI launcher and the offscreen clipboard.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class UnknownSMBusDialogInteractionTests
    {
        #region Public

        /// <summary>
        /// Leaves the owner unchanged when the notification supplies no controllers.
        /// </summary>
        /// <param name="omitEvent">Whether to omit the notification entirely.</param>
        [TestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public async Task NotificationWithoutCandidatesDoesNotOpenADialog(bool omitEvent)
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(async () =>
            {
                var owner    = new Window();
                var launcher = new SimulatedUriLauncher();
                var service  = new AvaloniaUnknownSMBusDialogService(owner, launcher);
                var args     = omitEvent
                    ? null
                    : new UnknownSMBusCandidatesEventArgs(Array.Empty<SMBusCandidateModel>(), null, null, null, null);

                try
                {
                    owner.Show();

                    // Act
                    await service.ShowAsync(args).WaitAsync(TimeSpan.FromSeconds(5));

                    // Assert
                    Assert.IsEmpty(owner.OwnedWindows);
                    Assert.IsEmpty(launcher.Requests);
                }
                finally
                {
                    owner.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Checks that the SMBus dialog only copies or opens the issue link when requested.
        /// A failed launch displays an error.
        /// </summary>
        /// <param name="action">The selected dialog button.</param>
        /// <param name="launchSucceeds">Whether the simulated platform accepts a launch.</param>
        [TestMethod]
        [DataRow(DialogButtonType.No, false)]
        [DataRow(DialogButtonType.Custom, false)]
        [DataRow(DialogButtonType.Yes, true)]
        [DataRow(DialogButtonType.Yes, false)]
        public async Task NotificationRoutesTheSelectedAction(DialogButtonType action, bool launchSucceeds)
        {
            // Arrange
            await using var session = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await session.Dispatch(async () =>
            {
                const string OriginalClipboardText = "Offscreen clipboard baseline";
                var owner    = new Window();
                var launcher = new SimulatedUriLauncher { AcceptsUri = launchSucceeds };
                var service  = new AvaloniaUnknownSMBusDialogService(owner, launcher);
                var args     = new UnknownSMBusCandidatesEventArgs(
                    new[] { new SMBusCandidateModel { VendorID = 0x8086, DeviceID = 0xBEEF, PCIAddress = 0x00001F03 } },
                    "Test CPU", "Test OS", null, null);
                var expectedUri = AvaloniaUnknownSMBusDialogService.CreateIssueUri(args);

                try
                {
                    owner.Show();
                    var clipboard = owner.Clipboard;

                    Assert.IsNotNull(clipboard);
                    await clipboard.SetTextAsync(OriginalClipboardText);
                    var pending = service.ShowAsync(args);
                    Dispatcher.UIThread.RunJobs();

                    var dialog = owner.OwnedWindows.OfType<MessageBox>().Single();
                    Assert.AreEqual(LanguageResources.UnknownSMBusDialogTitle, dialog.Title);
                    StringAssert.Contains(dialog.Message, "PCI 00001F03: 8086:BEEF");
                    CollectionAssert.AreEqual(
                        new[] { DialogButtonType.Yes, DialogButtonType.Custom, DialogButtonType.No },
                        dialog.DialogButtons.Select(button => button.ButtonType).ToArray());
                    Assert.AreEqual(DialogButtonType.No, dialog.DialogButtons.Single(button => button.IsDefault).ButtonType);
                    Assert.IsFalse(pending.IsCompleted);

                    // Act
                    var actionText = action switch
                    {
                        DialogButtonType.Yes    => LanguageResources.UnknownSMBusDialogOpenIssue,
                        DialogButtonType.Custom => LanguageResources.UnknownSMBusDialogCopyLink,
                        _                       => LanguageResources.UnknownSMBusDialogLater
                    };
                    PressButton(dialog, actionText);
                    Dispatcher.UIThread.RunJobs();

                    if (action == DialogButtonType.Yes && !launchSucceeds)
                    {
                        var error = owner.OwnedWindows.OfType<MessageBox>().Single();

                        Assert.AreEqual(LanguageResources.UnknownSMBusDialogLaunchFailed, error.Message);
                        PressButton(error, error.DialogButtons.Single().Content);
                        Dispatcher.UIThread.RunJobs();
                    }

                    await pending.WaitAsync(TimeSpan.FromSeconds(5));
                    var clipboardText = await clipboard.TryGetTextAsync();

                    // Assert
                    Assert.IsEmpty(owner.OwnedWindows);
                    Assert.AreEqual(action == DialogButtonType.Custom ? expectedUri.AbsoluteUri : OriginalClipboardText, clipboardText);
                    if (action == DialogButtonType.Yes)
                    {
                        Assert.AreEqual(expectedUri, launcher.Requests.Single());
                    }
                    else
                    {
                        Assert.IsEmpty(launcher.Requests);
                    }
                }
                finally
                {
                    owner.Close();
                }
            }, CancellationToken.None);
        }

        #endregion

        #region Private

        /// <summary>
        /// Runs the command bound to the matching rendered dialog button.
        /// </summary>
        /// <param name="dialog">The dialog containing the button.</param>
        /// <param name="content">The localized button content.</param>
        private static void PressButton(MessageBox dialog, string content)
        {
            var button = dialog.GetVisualDescendants().OfType<Button>().Single(item => Equals(item.Content, content));

            Assert.IsNotNull(button.Command);
            Assert.IsTrue(button.Command.CanExecute(button.CommandParameter));
            button.Command.Execute(button.CommandParameter);
        }

        #endregion
    }
}
