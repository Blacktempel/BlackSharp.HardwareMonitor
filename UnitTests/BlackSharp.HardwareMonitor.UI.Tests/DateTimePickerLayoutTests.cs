// SPDX-License-Identifier: MPL-2.0

using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies that the date and time picker templates keep their layout synchronized with the application's scale.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class DateTimePickerLayoutTests
    {
        #region Public

        /// <summary>
        /// Verifies that the picker widths match their presenters and that both popups reserve the same space for the selected value.
        /// </summary>
        [TestMethod]
        public async Task PickersAndTheirPresentersUseMatchingDimensions()
        {
            // Arrange
            await using var renderer = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await renderer.Dispatch(() =>
            {
                // Arrange
                var date          = new DateTimeOffset(2026, 5, 9, 0, 0, 0, TimeSpan.Zero);
                var time          = TimeSpan.FromMinutes(825);
                var datePicker    = new DatePicker { SelectedDate = date };
                var timePicker    = new TimePicker { SelectedTime = time };
                var datePresenter = new DatePickerPresenter { Date = date };
                var timePresenter = new TimePickerPresenter { Time = time };

                var window = new Window
                {
                    Width   = 940,
                    Height  = 720,
                    Content = new StackPanel { Children = { datePicker, timePicker, datePresenter, timePresenter } },
                };

                try
                {
                    // Act
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var month         = datePicker.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "PART_MonthTextBlock");
                    var dateHighlight = datePresenter.GetVisualDescendants().OfType<Rectangle>().Single(rectangle => rectangle.Name == "HighlightRect");
                    var timeHighlight = timePresenter.GetVisualDescendants().OfType<Rectangle>().Single(rectangle => rectangle.Name == "HighlightRect");

                    // Assert
                    Assert.IsGreaterThan(timePicker.MinWidth, datePicker.MinWidth);
                    Assert.AreEqual(datePicker.MinWidth, datePresenter.Width);
                    Assert.AreEqual(timePicker.MinWidth, timePresenter.Width);
                    Assert.IsGreaterThan(0D, dateHighlight.Height);
                    Assert.AreEqual(dateHighlight.Height, timeHighlight.Height);
                    Assert.IsGreaterThan(0D, month.Padding.Left);
                    Assert.AreEqual(date, datePicker.SelectedDate);
                    Assert.AreEqual(time, timePicker.SelectedTime);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        /// <summary>
        /// Verifies that switching to the year view preserves the calendar width and selected date.
        /// </summary>
        [TestMethod]
        public async Task CalendarViewKeepsItsWidthWhenBrowsingMonthsAndYears()
        {
            // Arrange
            await using var renderer = HeadlessUnitTestSession.StartNew(typeof(MosaicWindowTests.ApplicationBuilder));

            await renderer.Dispatch(() =>
            {
                // Arrange
                var date     = new DateTime(2026, 5, 9);
                var calendar = new Calendar { DisplayDate = date, SelectedDate = date, HorizontalAlignment = HorizontalAlignment.Left };
                var picker   = new CalendarDatePicker { SelectedDate = date };

                var window = new Window
                {
                    Width   = 820,
                    Height  = 720,
                    Content = new StackPanel { Children = { picker, calendar } },
                };

                try
                {
                    window.Show();
                    Dispatcher.UIThread.RunJobs();

                    var header = calendar.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PART_HeaderButton");
                    var next   = calendar.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "PART_NextButton");
                    var day    = calendar.GetVisualDescendants().OfType<CalendarDayButton>().First();
                    var year   = calendar.GetVisualDescendants().OfType<CalendarButton>().First();

                    Assert.IsGreaterThan(0D, picker.MinHeight);
                    Assert.IsGreaterThan(0D, day.MinWidth);

                    // Act
                    next.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Dispatcher.UIThread.RunJobs();
                    var monthWidth = calendar.Bounds.Width;

                    header.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Dispatcher.UIThread.RunJobs();

                    // Assert
                    Assert.AreEqual(6, calendar.DisplayDate.Month);
                    Assert.AreEqual(CalendarMode.Year, calendar.DisplayMode);
                    Assert.AreEqual(monthWidth, calendar.Bounds.Width, 1D);
                    Assert.AreEqual(day.MinWidth, year.MinWidth);
                    Assert.AreEqual(date, calendar.SelectedDate);
                    Assert.AreEqual(date, picker.SelectedDate);
                }
                finally
                {
                    window.Close();
                }
            }, CancellationToken.None);
        }

        #endregion

    }
}
