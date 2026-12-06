// SPDX-License-Identifier: MPL-2.0

using Avalonia.Input;
using BlackSharp.MVVM.ComponentModel;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Input
{
    /// <summary>
    /// Provides client key gestures and the localized settings catalog.
    /// </summary>
    public sealed class ClientHotKeys : ViewModelBase
    {
        #region Fields

        /// <summary>
        /// Defines the extra modifiers allowed by key-only defaults.
        /// </summary>
        private const KeyModifiers AllModifiers = KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift | KeyModifiers.Meta;

        /// <summary>
        /// Defines the extra modifiers allowed by default search navigation without changing its direction.
        /// </summary>
        private const KeyModifiers SearchNavigationModifiers = KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Meta;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the shortcut that moves the selected connection tab to the left.
        /// </summary>
        public ClientHotKeyGesture MoveConnectionLeft { get; } = new(Key.PageUp, KeyModifiers.Control | KeyModifiers.Shift);

        /// <summary>
        /// Gets the shortcut that moves the selected connection tab to the right.
        /// </summary>
        public ClientHotKeyGesture MoveConnectionRight { get; } = new(Key.PageDown, KeyModifiers.Control | KeyModifiers.Shift);

        /// <summary>
        /// Gets the shortcut that opens the hardware search field.
        /// </summary>
        internal ClientHotKeyGesture FindHardware { get; } = new(Key.F, KeyModifiers.Control, AllModifiers & ~KeyModifiers.Control);

        /// <summary>
        /// Gets the shortcut that opens the focused sensor's action menu.
        /// </summary>
        internal ClientHotKeyGesture OpenSensorActions { get; } = new(Key.F10, KeyModifiers.Shift);

        /// <summary>
        /// Gets the shortcut that confirms the favorite name or opens the first hardware search result.
        /// </summary>
        public ClientHotKeyGesture Accept { get; } = new(Key.Enter, extraDefaultModifiers: AllModifiers);

        /// <summary>
        /// Gets the shortcut that dismisses a client editor, panel, or window.
        /// </summary>
        public ClientHotKeyGesture Dismiss { get; } = new(Key.Escape, extraDefaultModifiers: AllModifiers);

        /// <summary>
        /// Gets the shortcut that moves focus from the search field to its results.
        /// </summary>
        internal ClientHotKeyGesture FocusSearchResults { get; } = new(Key.Tab, extraDefaultModifiers: SearchNavigationModifiers);

        /// <summary>
        /// Gets the shortcut that returns focus from the search results to the search field.
        /// </summary>
        internal ClientHotKeyGesture FocusSearchField { get; } = new(Key.Tab, KeyModifiers.Shift, SearchNavigationModifiers);

        /// <summary>
        /// Gets the shortcut that focuses the previous search result.
        /// </summary>
        internal ClientHotKeyGesture PreviousResult { get; } = new(Key.Up, extraDefaultModifiers: AllModifiers);

        /// <summary>
        /// Gets the shortcut that focuses the next search result.
        /// </summary>
        internal ClientHotKeyGesture NextResult { get; } = new(Key.Down, extraDefaultModifiers: AllModifiers);

        /// <summary>
        /// Gets the shortcut that zooms in on the sensor history chart using the main keyboard.
        /// </summary>
        internal ClientHotKeyGesture ZoomIn { get; } = new(Key.OemPlus, extraDefaultModifiers: KeyModifiers.Shift);

        /// <summary>
        /// Gets the shortcut that zooms in on the sensor history chart using the numeric keypad.
        /// </summary>
        internal ClientHotKeyGesture ZoomInKeypad { get; } = new(Key.Add, extraDefaultModifiers: KeyModifiers.Shift);

        /// <summary>
        /// Gets the shortcut that zooms out of the sensor history chart using the main keyboard.
        /// </summary>
        internal ClientHotKeyGesture ZoomOut { get; } = new(Key.OemMinus, extraDefaultModifiers: KeyModifiers.Shift);

        /// <summary>
        /// Gets the shortcut that zooms out of the sensor history chart using the numeric keypad.
        /// </summary>
        internal ClientHotKeyGesture ZoomOutKeypad { get; } = new(Key.Subtract, extraDefaultModifiers: KeyModifiers.Shift);

        /// <summary>
        /// Gets the shortcut that resumes automatic overview using the main keyboard.
        /// </summary>
        internal ClientHotKeyGesture AutomaticOverview { get; } = new(Key.D0, extraDefaultModifiers: KeyModifiers.Shift);

        /// <summary>
        /// Gets the shortcut that resumes automatic overview using the numeric keypad.
        /// </summary>
        internal ClientHotKeyGesture AutomaticOverviewKeypad { get; } = new(Key.NumPad0, extraDefaultModifiers: KeyModifiers.Shift);

        /// <summary>
        /// Gets the localized shortcuts grouped by the UI context where they apply.
        /// </summary>
        public IReadOnlyList<ClientHotKeyGroup> Groups => Array.AsReadOnly<ClientHotKeyGroup>(
        [
            // The tab switcher handles cycling and cancellation in the framework.
            new(LanguageResources.HotKeysTabsHeader,
                new(LanguageResources.HotKeysNextTab, new ClientHotKeyGesture(Key.Tab, KeyModifiers.Control)),
                new(LanguageResources.HotKeysPreviousTab, new ClientHotKeyGesture(Key.Tab, KeyModifiers.Control | KeyModifiers.Shift)),
                new(LanguageResources.HotKeysMoveTabLeft, MoveConnectionLeft),
                new(LanguageResources.HotKeysMoveTabRight, MoveConnectionRight),
                new(LanguageResources.HotKeysCancelTabSwitch, new ClientHotKeyGesture(Key.Escape))),

            // The grid handles row navigation and selection-preserving scrolling.
            new(LanguageResources.HotKeysHardwareGridHeader,
                new(LanguageResources.SensorActionsHeader, OpenSensorActions),
                new(LanguageResources.HotKeysNavigateTree, new(Key.Left), new(Key.Right)),
                new(LanguageResources.HotKeysSelectRow, new(Key.Up), new(Key.Down), new(Key.PageUp), new(Key.PageDown), new(Key.Home), new(Key.End)),
                new(LanguageResources.HotKeysScrollGrid, new(Key.Up, KeyModifiers.Control), new(Key.Down, KeyModifiers.Control))),

            new(LanguageResources.HotKeysSearchHeader,
                new(LanguageResources.HardwareSearchHeader, FindHardware),
                new(LanguageResources.HotKeysOpenFirstResult, Accept),
                new(LanguageResources.HotKeysFocusResults, FocusSearchResults),
                new(LanguageResources.HotKeysFocusSearchField, FocusSearchField),
                new(LanguageResources.HotKeysNavigateResults, PreviousResult, NextResult),
                new(LanguageResources.CloseHeader, Dismiss)),

            new(LanguageResources.FavoriteSensorAlias,
                new(LanguageResources.SettingsSaveHeader, Accept),
                new(LanguageResources.CancelHeader, Dismiss)),

            new(LanguageResources.SensorHistoryHeader,
                new(LanguageResources.HotKeysZoomIn, ZoomIn, ZoomInKeypad),
                new(LanguageResources.HotKeysZoomOut, ZoomOut, ZoomOutKeypad),
                new(LanguageResources.SensorHistoryAutomaticOverviewButton, AutomaticOverview, AutomaticOverviewKeypad),
                new(LanguageResources.CloseHeader, Dismiss)),

            new(LanguageResources.HotKeysDialogsHeader,
                new(LanguageResources.HotKeysDefaultAction, new ClientHotKeyGesture(Key.Enter)),
                new(LanguageResources.HotKeysCloseOrCancel, new ClientHotKeyGesture(Key.Escape)),
                new($"{LanguageResources.CloseHeader}: {LanguageResources.SettingsWindowTitle}, {LanguageResources.OnScreenDisplayHeader}, {LanguageResources.SensorWarningsHeader}", Dismiss),
                new(LanguageResources.HotKeysCopyMessage, new ClientHotKeyGesture(Key.C, KeyModifiers.Control))),
        ]);

        #endregion

        #region Internal

        /// <summary>
        /// Notifies bindings that the localized shortcut catalog changed.
        /// </summary>
        internal void RefreshLocalization()
        {
            OnPropertyChanged(nameof(Groups));
        }

        #endregion
    }
}
