// SPDX-License-Identifier: MPL-2.0

using Avalonia.Input;
using ScottPlot.Avalonia;

namespace BlackSharp.HardwareMonitor.UI.Controls
{
    /// <summary>
    /// Processes history plot pointer input against the rendered axes.
    /// </summary>
    internal sealed class SensorHistoryPlot : AvaPlot
    {
        #region Fields

        /// <summary>
        /// Indicates that pointer processing failed.
        /// </summary>
        private bool _interactionFailed;

        #endregion

        #region Protected

        /// <inheritdoc/>
        protected override void OnPointerPressed(PointerPressedEventArgs e)
        {
            ProcessPointerInput(e);
        }

        /// <inheritdoc/>
        protected override void OnPointerMoved(PointerEventArgs e)
        {
            ProcessPointerInput(e);
        }

        /// <inheritdoc/>
        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            ProcessPointerInput(e);
        }

        /// <inheritdoc/>
        protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
        {
            ProcessPointerInput(e);
        }

        #endregion

        #region Private

        /// <summary>
        /// Dispatches a pointer event to ScottPlot when every current axis has been laid out.
        /// </summary>
        /// <param name="e">The pointer event.</param>
        private void ProcessPointerInput(PointerEventArgs e)
        {
            if (_interactionFailed)
            {
                return;
            }

            try
            {
                lock (Plot.Sync)
                {
                    if (!HasCurrentAxisLayout())
                    {
                        if (e is PointerReleasedEventArgs)
                        {
                            UserInputProcessor.ProcessLostFocus();
                            e.Pointer.Capture(null);
                        }

                        return;
                    }

                    switch (e)
                    {
                        case PointerPressedEventArgs pressed:
                            base.OnPointerPressed(pressed);
                            break;

                        case PointerReleasedEventArgs released:
                            base.OnPointerReleased(released);
                            break;

                        case PointerWheelEventArgs wheel:
                            base.OnPointerWheelChanged(wheel);
                            break;

                        default:
                            base.OnPointerMoved(e);
                            break;
                    }
                }
            }
            catch (Exception exception)
            {
                _interactionFailed = true;
                e.Pointer.Capture(null);

                InteractionFailed?.Invoke(this, exception);
            }
        }

        /// <summary>
        /// Checks that the last render recorded dimensions for the plot's current axes.
        /// </summary>
        /// <returns>Whether every axis is present in the last rendered layout.</returns>
        private bool HasCurrentAxisLayout()
        {
            var render = Plot.LastRender;
            if (render.Count == 0)
            {
                return false;
            }

            var layout = render.Layout;

            // ScottPlot #5169: check both last-render dictionaries for each current axis.
            foreach (var axis in Plot.Axes.GetAxes())
            {
                if (!layout.PanelSizes.ContainsKey(axis) || !layout.PanelOffsets.ContainsKey(axis))
                {
                    return false;
                }
            }

            return true;
        }

        #endregion

        #region Events

        /// <summary>
        /// Reports an exception from ScottPlot pointer processing.
        /// </summary>
        public event EventHandler<Exception> InteractionFailed;

        #endregion
    }
}
