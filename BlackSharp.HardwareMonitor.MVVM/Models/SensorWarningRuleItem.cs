// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.MVVM.ComponentModel;
using BlackSharp.MVVM.Models;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.MVVM.Models
{
    /// <summary>
    /// Holds editable values for one service-owned sensor warning rule.
    /// </summary>
    public sealed class SensorWarningRuleItem : ViewModelBase
    {
        #region Constructor

        /// <summary>
        /// Copies a rule into editable values.
        /// </summary>
        /// <param name="rule">The source rule.</param>
        public SensorWarningRuleItem(SensorWarningRule rule)
        {
            _rule      = rule?.Clone() ?? throw new ArgumentNullException(nameof(rule));
            _isEnabled = rule.IsEnabled;

            _threshold = double.IsNaN(rule.Threshold) || double.IsInfinity(rule.Threshold)
                ? 0
                : (decimal)Math.Clamp(rule.Threshold, (double)MinimumThreshold, (double)MaximumThreshold);

            _selectedComparison = Comparisons.FirstOrDefault(item => item.Value == rule.Comparison)
                               ?? Comparisons[0];
        }

        #endregion

        #region Fields

        /// <summary>
        /// Defines the lowest value accepted by the threshold editor.
        /// </summary>
        public const decimal MinimumThreshold = -1000000000000000000000000m;

        /// <summary>
        /// Defines the highest value accepted by the threshold editor.
        /// </summary>
        public const decimal MaximumThreshold = 1000000000000000000000000m;

        /// <summary>
        /// Retains the service rule identity while its editable values change.
        /// </summary>
        private readonly SensorWarningRule _rule;

        private bool _isEnabled;
        private decimal _threshold;
        private SelectionItem<SensorWarningComparison> _selectedComparison;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the rule identifier.
        /// </summary>
        public string ID => _rule.ID;

        /// <summary>
        /// Gets the comparison choices.
        /// </summary>
        public IReadOnlyList<SelectionItem<SensorWarningComparison>> Comparisons { get; } =
            new[]
            {
                new SelectionItem<SensorWarningComparison>(SensorWarningComparison.Above, LanguageResources.SensorWarningAboveHeader),
                new SelectionItem<SensorWarningComparison>(SensorWarningComparison.Below, LanguageResources.SensorWarningBelowHeader),
            };

        /// <summary>
        /// Gets or sets whether the service evaluates this rule.
        /// </summary>
        public bool IsEnabled
        {
            get => _isEnabled;
            set => SetField(ref _isEnabled, value);
        }

        /// <summary>
        /// Gets or sets the limit in the sensor's source unit.
        /// </summary>
        public decimal Threshold
        {
            get => _threshold;
            set => SetField(ref _threshold, value);
        }

        /// <summary>
        /// Gets or sets the comparison direction.
        /// </summary>
        public SelectionItem<SensorWarningComparison> SelectedComparison
        {
            get => _selectedComparison;
            set => SetField(ref _selectedComparison, value ?? Comparisons[0]);
        }

        #endregion

        #region Public

        /// <summary>
        /// Creates a service rule from the current editor values.
        /// </summary>
        /// <returns>A rule with the edited threshold, comparison, and enabled state.</returns>
        public SensorWarningRule ToRule()
        {
            var rule = _rule.Clone();

            rule.IsEnabled  = IsEnabled;
            rule.Threshold  = (double)Threshold;
            rule.Comparison = SelectedComparison?.Value ?? SensorWarningComparison.Above;

            return rule;
        }

        #endregion
    }
}
