// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Collections;
using BlackSharp.HardwareMonitor.MVVM.Models;
using BlackSharp.HardwareMonitor.MVVM.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.MVVM.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Edits service-owned warning rules for one selected live sensor.
    /// </summary>
    public sealed class SensorWarningWindowViewModel : ViewModelBase, ILocalizedViewModel
    {
        #region Constructor

        /// <summary>
        /// Initializes the editor for a live sensor.
        /// </summary>
        /// <param name="session">The session used to retrieve and update rules.</param>
        /// <param name="sensor">The selected sensor node.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="session"/> or <paramref name="sensor"/> is <see langword="null"/>.
        /// </exception>
        public SensorWarningWindowViewModel(
            HardwareMonitorSessionViewModel session,
            HardwareTreeNodeViewModel sensor)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _sensor  = sensor  ?? throw new ArgumentNullException(nameof(sensor ));

            AddRuleCommand    = new RelayCommand(AddRule);
            RemoveRuleCommand = new RelayCommand<SensorWarningRuleItem>(RemoveRule);
            LoadCommand       = new AsyncRelayCommand(LoadAsync);
            SaveCommand       = new AsyncRelayCommand(SaveAndCloseAsync);
            CancelCommand     = new RelayCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty));

            LocalizedViewModelSubscriptions.Register(this);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Identifies the sensor whose rules are edited.
        /// </summary>
        private readonly HardwareTreeNodeViewModel _sensor;

        /// <summary>
        /// The session used to refresh, update and remove warning rules.
        /// </summary>
        private readonly HardwareMonitorSessionViewModel _session;

        /// <summary>
        /// Stores copies of the loaded rules keyed by rule identifier.
        /// </summary>
        private readonly Dictionary<string, SensorWarningRule> _originalRules = new(StringComparer.OrdinalIgnoreCase);

        private bool _isBusy;

        /// <summary>
        /// Indicates whether the editable rules have been loaded successfully.
        /// </summary>
        private bool _isLoaded;
        private string _statusText = string.Empty;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the selected sensor's name.
        /// </summary>
        public string SensorName => _sensor.Name;

        /// <summary>
        /// Gets the localized warning title followed by the sensor name.
        /// </summary>
        public string Title => $"{LanguageResources.SensorWarningsHeader} - {SensorName}";

        /// <summary>
        /// Gets the selected sensor's canonical unit.
        /// </summary>
        public string Unit => _sensor.SensorUnit;

        /// <summary>
        /// Gets whether rules are loaded and the session permits warning rule changes.
        /// </summary>
        public bool CanEdit => _isLoaded && _session.CanManageSensorWarnings;

        /// <summary>
        /// Gets whether a rule load or save is in progress.
        /// </summary>
        public bool IsBusy
        {
            get => _isBusy;
            private set => SetField(ref _isBusy, value);
        }

        /// <summary>
        /// Gets the latest request error message, or an empty string.
        /// </summary>
        public string StatusText
        {
            get => _statusText;
            private set => SetField(ref _statusText, value ?? string.Empty);
        }

        /// <summary>
        /// Gets editable rules for the selected sensor.
        /// </summary>
        public ObservableCollectionEx<SensorWarningRuleItem> Rules { get; } = new();

        /// <summary>
        /// Gets the command that creates an unsaved rule.
        /// </summary>
        public IRelayCommand AddRuleCommand { get; }

        /// <summary>
        /// Gets the command that removes one rule from the pending edits.
        /// </summary>
        public IRelayCommand<SensorWarningRuleItem> RemoveRuleCommand { get; }

        /// <summary>
        /// Gets the command that refreshes and loads the selected sensor's warning rules.
        /// </summary>
        public IAsyncRelayCommand LoadCommand { get; }

        /// <summary>
        /// Gets the command that invokes <see cref="SaveAndCloseAsync"/>.
        /// </summary>
        public IAsyncRelayCommand SaveCommand { get; }

        /// <summary>
        /// Gets the command that requests closing the warning editor.
        /// </summary>
        public IRelayCommand CancelCommand { get; }

        #endregion

        #region Public

        /// <summary>
        /// Refreshes the session's warning rules and rebuilds the editable list for the selected sensor.
        /// </summary>
        /// <returns>A task that represents the load attempt.</returns>
        /// <remarks>Request failures populate <see cref="StatusText"/>.</remarks>
        public async Task LoadAsync()
        {
            if (IsBusy)
            {
                return;
            }

            IsBusy = true;

            try
            {
                await _session.RefreshSensorWarningRulesAsync(CancellationToken.None).ConfigureAwait(true);

                ReloadRules();
                _isLoaded = true;

                OnPropertyChanged(nameof(CanEdit));

                StatusText = string.Empty;
            }
            catch (Exception ex)
            {
                StatusText = ex.GetBaseException().Message;
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>
        /// Submits rule edits and requests closing the editor on success.
        /// </summary>
        /// <returns>A task that represents the save attempt.</returns>
        /// <remarks>
        /// An idle editor also requests closing when <see cref="CanEdit"/> is <see langword="false"/>.
        /// Request failures populate <see cref="StatusText"/>.
        /// </remarks>
        public async Task SaveAndCloseAsync()
        {
            if (IsBusy)
            {
                return;
            }

            if (!CanEdit)
            {
                CloseRequested?.Invoke(this, EventArgs.Empty);

                return;
            }

            IsBusy = true;

            try
            {
                var currentRules = Rules.Select(item => item.ToRule()).ToArray();

                var currentIDs = new HashSet<string>(currentRules.Select(rule => rule.ID), StringComparer.OrdinalIgnoreCase);

                // Request deletion for each loaded rule omitted from the current edit list.
                foreach (var originalID in _originalRules.Keys.Where(id => !currentIDs.Contains(id)))
                {
                    await _session.RemoveSensorWarningRuleAsync(originalID, CancellationToken.None).ConfigureAwait(true);
                }

                // Submit each current rule that is new or has different editable values.
                foreach (var rule in currentRules)
                {
                    if (!_originalRules.TryGetValue(rule.ID, out var original) || !RulesEqual(original, rule))
                    {
                        await _session.UpsertSensorWarningRuleAsync(rule, CancellationToken.None).ConfigureAwait(true);
                    }
                }

                StatusText = string.Empty;

                CloseRequested?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                StatusText = ex.GetBaseException().Message;
            }
            finally
            {
                IsBusy = false;
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Updates the localized warning dialog title.
        /// </summary>
        void ILocalizedViewModel.RefreshLocalization()
        {
            OnPropertyChanged(nameof(SensorName));
            OnPropertyChanged(nameof(Title     ));
        }

        /// <summary>
        /// Adds an enabled rule initialized from the latest sensor reading.
        /// </summary>
        private void AddRule()
        {
            if (!CanEdit || IsBusy)
            {
                return;
            }

            var value = _sensor.SensorRawValue;

            var threshold = value.HasValue
                         && !double.IsNaN(value.Value)
                         && !double.IsInfinity(value.Value)
                ? Math.Clamp(value.Value,
                    (double)SensorWarningRuleItem.MinimumThreshold,
                    (double)SensorWarningRuleItem.MaximumThreshold)
                : 0;

            Rules.Add(new SensorWarningRuleItem(new SensorWarningRule
            {
                HardwareID = _sensor.SensorHardwareID,
                SensorID   = _sensor.SensorID,
                Threshold  = threshold,
                IsEnabled  = true,
            }));
        }

        /// <summary>
        /// Removes a pending rule from the editor.
        /// </summary>
        /// <param name="item">The rule to remove.</param>
        private void RemoveRule(SensorWarningRuleItem item)
        {
            if (!CanEdit || IsBusy || item == null)
            {
                return;
            }

            Rules.Remove(item);
        }

        /// <summary>
        /// Rebuilds editor items from the latest service rules for this sensor.
        /// </summary>
        private void ReloadRules()
        {
            Rules.Clear();
            _originalRules.Clear();

            // Copy each matching rule into the original rule map and add its editable item.
            foreach (var rule in _session.SensorWarningRules.Where(rule =>
                string.Equals(rule.HardwareID, _sensor.SensorHardwareID, StringComparison.OrdinalIgnoreCase)
             && string.Equals(rule.SensorID, _sensor.SensorID, StringComparison.OrdinalIgnoreCase)))
            {
                _originalRules.Add(rule.ID, rule.Clone());
                Rules.Add(new SensorWarningRuleItem(rule));
            }
        }

        /// <summary>
        /// Compares the enabled state, comparison and threshold of two rules.
        /// </summary>
        /// <param name="first">The loaded rule.</param>
        /// <param name="second">The edited rule.</param>
        /// <returns><see langword="true"/> when all three editable values match.</returns>
        private static bool RulesEqual(SensorWarningRule first, SensorWarningRule second)
        {
            return first.IsEnabled  == second.IsEnabled
                && first.Comparison == second.Comparison
                && first.Threshold  == second.Threshold;
        }

        #endregion

        #region Events

        /// <summary>
        /// Occurs when a command requests that the window close.
        /// </summary>
        public event EventHandler CloseRequested;

        #endregion
    }
}
