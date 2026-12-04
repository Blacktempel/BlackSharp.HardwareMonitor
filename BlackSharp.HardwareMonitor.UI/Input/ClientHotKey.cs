// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.UI.Input
{
    /// <summary>
    /// Associates a localized action label with the shortcuts shown for that action.
    /// </summary>
    public sealed class ClientHotKey
    {
        #region Constructor

        /// <summary>
        /// Creates a settings row from an action and its gestures.
        /// </summary>
        /// <param name="action">The localized action label.</param>
        /// <param name="gestures">The gestures that trigger the action.</param>
        internal ClientHotKey(string action, params ClientHotKeyGesture[] gestures)
        {
            Action    = action;
            Shortcuts = Array.AsReadOnly(gestures);
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the localized action label.
        /// </summary>
        public string Action { get; }

        /// <summary>
        /// Gets the observable shortcuts that trigger this action.
        /// </summary>
        public IReadOnlyList<ClientHotKeyGesture> Shortcuts { get; }

        #endregion
    }
}
