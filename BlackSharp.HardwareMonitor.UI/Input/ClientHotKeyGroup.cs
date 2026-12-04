// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitor.UI.Input
{
    /// <summary>
    /// Groups client shortcut rows by UI context.
    /// </summary>
    public sealed class ClientHotKeyGroup
    {
        #region Constructor

        /// <summary>
        /// Creates a settings section with a heading and shortcut rows.
        /// </summary>
        /// <param name="header">The localized section heading.</param>
        /// <param name="items">The shortcuts available in this section.</param>
        internal ClientHotKeyGroup(string header, params ClientHotKey[] items)
        {
            Header = header;
            Items  = Array.AsReadOnly(items);
        }

        #endregion

        #region Properties

        /// <summary>
        /// Gets the localized section heading.
        /// </summary>
        public string Header { get; }

        /// <summary>
        /// Gets the shortcuts shown in the section.
        /// </summary>
        public IReadOnlyList<ClientHotKey> Items { get; }

        #endregion
    }
}
