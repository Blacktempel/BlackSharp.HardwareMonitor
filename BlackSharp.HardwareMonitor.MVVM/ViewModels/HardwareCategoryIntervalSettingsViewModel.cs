// SPDX-License-Identifier: MPL-2.0

using BlackSharp.MVVM.ComponentModel;

namespace BlackSharp.HardwareMonitor.MVVM.ViewModels
{
    /// <summary>
    /// Edits one polling or rediscovery interval.
    /// </summary>
    public sealed class HardwareCategoryIntervalSettingsViewModel : ViewModelBase
    {
        #region Constructor

        /// <summary>
        /// Creates an interval editor with its override, inherited value and supported range.
        /// </summary>
        /// <param name="interval">The custom interval, or <see langword="null"/> to inherit the default.</param>
        /// <param name="defaultInterval">The currently inherited interval.</param>
        /// <param name="minimumInterval">The shortest supported custom interval.</param>
        /// <param name="maximumInterval">The longest supported custom interval.</param>
        /// <param name="canChangeInterval">Whether the interval can be edited.</param>
        /// <param name="useDefaultIntervalToolTip">The description of the default interval switch.</param>
        /// <param name="intervalToolTip">The description of the interval field.</param>
        public HardwareCategoryIntervalSettingsViewModel(
            TimeSpan? interval,
            TimeSpan defaultInterval,
            TimeSpan minimumInterval,
            TimeSpan maximumInterval,
            bool canChangeInterval,
            string useDefaultIntervalToolTip,
            string intervalToolTip)
        {
            MinimumMilliseconds         = (decimal)minimumInterval.TotalMilliseconds;
            MaximumMilliseconds         = (decimal)maximumInterval.TotalMilliseconds;
            CanChangeInterval           = canChangeInterval;
            UseDefaultIntervalToolTip   = useDefaultIntervalToolTip;
            IntervalToolTip             = intervalToolTip;

            _defaultIntervalMilliseconds = (decimal)defaultInterval.TotalMilliseconds;
            _intervalMilliseconds        = interval.HasValue
                ? (decimal)interval.Value.TotalMilliseconds
                : _defaultIntervalMilliseconds;
            _useDefaultInterval          = !interval.HasValue;
        }

        #endregion

        #region Fields

        /// <summary>
        /// The currently inherited interval in milliseconds.
        /// </summary>
        private decimal _defaultIntervalMilliseconds;

        /// <summary>
        /// The saved custom value in milliseconds.
        /// </summary>
        private decimal _intervalMilliseconds;

        private string _intervalToolTip;

        /// <summary>
        /// Whether the editor displays the inherited interval.
        /// </summary>
        private bool    _useDefaultInterval;

        private string _useDefaultIntervalToolTip;

        #endregion

        #region Properties

        /// <summary>
        /// Gets whether the interval can be edited.
        /// </summary>
        public bool CanChangeInterval { get; }

        /// <summary>
        /// Gets whether the custom value can be edited.
        /// </summary>
        public bool CanEditCustomInterval => CanChangeInterval && !UseDefaultInterval;

        /// <summary>
        /// Gets whether the editor inherits the default or has a custom value within the supported range.
        /// </summary>
        internal bool IsIntervalValid => UseDefaultInterval
            || (_intervalMilliseconds >= MinimumMilliseconds
             && _intervalMilliseconds <= MaximumMilliseconds);

        /// <summary>
        /// Gets or sets the displayed interval in milliseconds.
        /// </summary>
        public decimal IntervalMilliseconds
        {
            get => UseDefaultInterval ? _defaultIntervalMilliseconds : _intervalMilliseconds;
            set => SetField(ref _intervalMilliseconds, value);
        }

        /// <summary>
        /// Gets the description of the interval field.
        /// </summary>
        public string IntervalToolTip
        {
            get => _intervalToolTip;
            private set => SetField(ref _intervalToolTip, value);
        }

        /// <summary>
        /// Gets the longest supported custom interval in milliseconds.
        /// </summary>
        public decimal MaximumMilliseconds { get; }

        /// <summary>
        /// Gets the shortest supported custom interval in milliseconds.
        /// </summary>
        public decimal MinimumMilliseconds { get; }

        /// <summary>
        /// Gets or sets whether to use the inherited interval.
        /// </summary>
        public bool UseDefaultInterval
        {
            get => _useDefaultInterval;
            set
            {
                if (SetField(ref _useDefaultInterval, value))
                {
                    OnPropertyChanged(nameof(CanEditCustomInterval));
                    OnPropertyChanged(nameof(IntervalMilliseconds ));
                }
            }
        }

        /// <summary>
        /// Gets the description of the default interval switch.
        /// </summary>
        public string UseDefaultIntervalToolTip
        {
            get => _useDefaultIntervalToolTip;
            private set => SetField(ref _useDefaultIntervalToolTip, value);
        }

        #endregion

        #region Public

        /// <summary>
        /// Returns the configured custom interval.
        /// </summary>
        /// <returns>The interval override, or <see langword="null"/> when the default is selected.</returns>
        public TimeSpan? GetInterval()
        {
            return UseDefaultInterval
                 ? null
                 : TimeSpan.FromMilliseconds(decimal.ToDouble(_intervalMilliseconds));
        }

        /// <summary>
        /// Updates the default shown by the interval editor.
        /// </summary>
        /// <param name="defaultInterval">The new inherited interval.</param>
        public void UpdateDefaultInterval(TimeSpan defaultInterval)
        {
            _defaultIntervalMilliseconds = (decimal)defaultInterval.TotalMilliseconds;

            if (UseDefaultInterval)
            {
                OnPropertyChanged(nameof(IntervalMilliseconds));
            }
        }

        #endregion

        #region Internal

        /// <summary>
        /// Updates the descriptions of the interval field and its default switch.
        /// </summary>
        /// <param name="useDefaultIntervalToolTip">The translated description of the default interval switch.</param>
        /// <param name="intervalToolTip">The translated description of the interval field.</param>
        internal void RefreshLocalization(string useDefaultIntervalToolTip, string intervalToolTip)
        {
            UseDefaultIntervalToolTip = useDefaultIntervalToolTip;
            IntervalToolTip           = intervalToolTip;
        }

        #endregion
    }
}
