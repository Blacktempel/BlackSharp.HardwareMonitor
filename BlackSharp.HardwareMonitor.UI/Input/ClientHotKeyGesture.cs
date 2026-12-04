// SPDX-License-Identifier: MPL-2.0

using Avalonia.Input;
using BlackSharp.MVVM.ComponentModel;

namespace BlackSharp.HardwareMonitor.UI.Input
{
    /// <summary>
    /// Provides the current gesture and display text for a keyboard shortcut.
    /// </summary>
    public sealed class ClientHotKeyGesture : ViewModelBase
    {
        #region Constructor

        /// <summary>
        /// Initializes the shortcut with its default key and modifiers.
        /// </summary>
        /// <param name="key">The default key.</param>
        /// <param name="modifiers">The modifiers required by the default gesture.</param>
        /// <param name="extraDefaultModifiers">Additional modifiers accepted by the default gesture in key handlers.</param>
        internal ClientHotKeyGesture(Key key, KeyModifiers modifiers = KeyModifiers.None,
            KeyModifiers extraDefaultModifiers = KeyModifiers.None)
        {
            _defaultGesture        = new KeyGesture(key, modifiers);
            _extraDefaultModifiers = extraDefaultModifiers;
            _gesture               = _defaultGesture;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the gesture that uses the default modifier tolerance.
        /// </summary>
        private readonly KeyGesture _defaultGesture;

        /// <summary>
        /// Stores the modifiers that may accompany the default gesture.
        /// </summary>
        private readonly KeyModifiers _extraDefaultModifiers;

        private KeyGesture _gesture;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the current gesture. Assigning a new gesture updates its display text.
        /// </summary>
        public KeyGesture Gesture
        {
            get => _gesture;
            internal set
            {
                ArgumentNullException.ThrowIfNull(value);

                if (SetField(ref _gesture, value))
                {
                    OnPropertyChanged(nameof(DisplayText));
                }
            }
        }

        /// <summary>
        /// Gets the key combination formatted for the shortcut text box.
        /// </summary>
        public string DisplayText
        {
            get
            {
                var gesture = Gesture;

                if (gesture.KeyModifiers == KeyModifiers.None)
                {
                    return gesture.Key switch
                    {
                        Key.Left     => "←",
                        Key.Right    => "→",
                        Key.Up       => "↑",
                        Key.Down     => "↓",
                        Key.OemPlus  => "+",
                        Key.OemMinus => "−",
                        Key.Add      => "Num +",
                        Key.Subtract => "Num −",
                        Key.D0       => "0",
                        Key.NumPad0  => "Num 0",
                        _            => gesture.ToString("p", null),
                    };
                }

                return gesture.ToString("p", null);
            }
        }

        #endregion

        #region Internal

        /// <summary>
        /// Matches the current gesture and allows the additional default modifiers for the default gesture.
        /// </summary>
        /// <param name="e">The key event to check.</param>
        /// <returns><see langword="true"/> if the key and modifiers match.</returns>
        internal bool Matches(KeyEventArgs e)
        {
            var gesture = Gesture;

            return gesture.Matches(e)
                || (_extraDefaultModifiers != KeyModifiers.None
                 && _defaultGesture.Equals(gesture)
                 && e.Key == gesture.Key
                 && (e.KeyModifiers & ~_extraDefaultModifiers) == gesture.KeyModifiers);
        }

        #endregion
    }
}
