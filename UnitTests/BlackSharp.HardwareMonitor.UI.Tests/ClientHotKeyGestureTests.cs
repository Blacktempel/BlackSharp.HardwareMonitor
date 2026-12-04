// SPDX-License-Identifier: MPL-2.0

using Avalonia.Input;
using BlackSharp.HardwareMonitor.UI.Input;

namespace BlackSharp.HardwareMonitor.UI.Tests
{
    /// <summary>
    /// Verifies keyboard navigation modifiers and readable shortcut labels.
    /// </summary>
    [TestClass]
    public sealed class ClientHotKeyGestureTests
    {
        #region Public

        /// <summary>
        /// Verifies that Shift continues to distinguish forward and backward search navigation.
        /// </summary>
        /// <param name="modifiers">The key modifiers in the Tab gesture.</param>
        /// <param name="backward">Whether the gesture returns focus to the search field.</param>
        [DataRow(KeyModifiers.None, false)]
        [DataRow(KeyModifiers.Control, false)]
        [DataRow(KeyModifiers.Shift, true)]
        [DataRow(KeyModifiers.Shift | KeyModifiers.Alt, true)]
        [TestMethod]
        public void SearchNavigationPreservesItsShiftDirection(KeyModifiers modifiers, bool backward)
        {
            // Arrange
            var shortcuts = new ClientHotKeys();
            var key = new KeyEventArgs { Key = Key.Tab, KeyModifiers = modifiers };

            // Act
            var forwards = shortcuts.FocusSearchResults.Matches(key);
            var backwards = shortcuts.FocusSearchField.Matches(key);

            // Assert
            Assert.AreEqual(!backward, forwards);
            Assert.AreEqual(backward, backwards);
        }

        /// <summary>
        /// Verifies that extra modifiers are allowed only for the default gesture.
        /// </summary>
        [TestMethod]
        public void CustomGestureRequiresExactModifiers()
        {
            // Arrange
            var shortcut = new ClientHotKeyGesture(Key.Enter, extraDefaultModifiers: KeyModifiers.Shift);
            var enter = new KeyEventArgs { Key = Key.Enter, KeyModifiers = KeyModifiers.Shift };
            var escape = new KeyEventArgs { Key = Key.Escape };
            var shiftedEscape = new KeyEventArgs { Key = Key.Escape, KeyModifiers = KeyModifiers.Shift };

            // Act
            var defaultMatches = shortcut.Matches(enter);
            shortcut.Gesture = new KeyGesture(Key.Escape);

            // Assert
            Assert.IsTrue(defaultMatches);
            Assert.IsTrue(shortcut.Matches(escape));
            Assert.IsFalse(shortcut.Matches(shiftedEscape));
            Assert.IsFalse(shortcut.Matches(enter));
        }

        /// <summary>
        /// Verifies the distinction between arrow, main keyboard and keypad labels.
        /// </summary>
        /// <param name="key">The key that is displayed.</param>
        /// <param name="label">The expected shortcut label.</param>
        [DataRow(Key.Left, "←")]
        [DataRow(Key.Right, "→")]
        [DataRow(Key.Up, "↑")]
        [DataRow(Key.Down, "↓")]
        [DataRow(Key.OemPlus, "+")]
        [DataRow(Key.OemMinus, "−")]
        [DataRow(Key.Add, "Num +")]
        [DataRow(Key.Subtract, "Num −")]
        [DataRow(Key.D0, "0")]
        [DataRow(Key.NumPad0, "Num 0")]
        [TestMethod]
        public void KeyOnlyLabelsRepresentPhysicalKeyFamilies(Key key, string label)
        {
            // Arrange
            var shortcut = new ClientHotKeyGesture(key);

            // Act
            var displayText = shortcut.DisplayText;

            // Assert
            Assert.AreEqual(label, displayText);
        }

        #endregion
    }
}
