// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.StreamDeck.Actions;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using System.Globalization;
using System.Net;
using System.Text;

namespace BlackSharp.HardwareMonitor.StreamDeck.Rendering
{
    /// <summary>
    /// Produces adaptive SVG artwork for keypad and encoder sensor surfaces.
    /// </summary>
    internal static class SensorSvgRenderer
    {
        #region Internal

        /// <summary>
        /// Renders a sensor surface as an SVG data URL accepted by Stream Deck.
        /// </summary>
        /// <param name="context">The render context.</param>
        /// <param name="target">The target surface.</param>
        /// <returns>A Base64-encoded SVG data URL.</returns>
        internal static string RenderDataUrl(SensorRenderContext context, SensorRenderTarget target)
        {
            var svg   = Render(context, target);
            var bytes = Encoding.UTF8.GetBytes(svg);

            return "data:image/svg+xml;base64," + Convert.ToBase64String(bytes);
        }

        /// <summary>
        /// Renders a sensor surface as SVG markup.
        /// </summary>
        /// <param name="context">The render context.</param>
        /// <param name="target">The target surface.</param>
        /// <returns>The complete SVG document.</returns>
        internal static string Render(SensorRenderContext context, SensorRenderTarget target)
        {
            ArgumentNullException.ThrowIfNull(context);

            var isKey    = target == SensorRenderTarget.Key;
            var width    = isKey ? 144d : 200d;
            var height   = isKey ? 144d : 100d;

            var settings = context.Settings;
            var sensor   = context.Sensor;

            var color    = GetStatusColor(context);

            var status   = sensor?.Value is { } value
                ? FormatValue(value, sensor.Unit, settings)
                : context.StatusText;

            var icon     = sensor == null ? GetStatusIcon(context.Status) : GetSensorIcon(sensor.SensorKind);

            var title    = settings.ShowSensorName   ? sensor?.SensorName   ?? context.StatusText : string.Empty;
            var hardware = settings.ShowHardwareName ? sensor?.HardwareName ?? string.Empty       : string.Empty;

            var showTitle    = !string.IsNullOrWhiteSpace(title);
            var showHardware = !string.IsNullOrWhiteSpace(hardware);
            var labelCount   = (showTitle ? 1 : 0) + (showHardware ? 1 : 0);
            var showGraph    = settings.ViewMode != SensorViewMode.ValueOnly && context.History.Count > 0;
            var graphFocused = settings.ViewMode == SensorViewMode.GraphFocused;

            var iconBesideValue = labelCount == 0 && settings.ShowIcon;
            var centerLabels    = isKey && !settings.ShowIcon;
            var iconLeft        = isKey ? 10 : 9;
            var iconTop         = isKey ? 10d : 12d;
            var iconScale       = isKey ? 0.75 : 0.68;
            var iconHeight      = 24 * iconScale;
            var titleAnchor     = centerLabels ? "middle" : "start";
            var titleSize       = isKey ? 12 : 11;
            var titleLength     = isKey ? 18 : 24;
            var hardwareLength  = isKey ? 24 : 29;
            var labelSpacing    = isKey ? 15d : 12d;

            if (isKey && settings.ShowIcon)
            {
                titleLength    = 15;
                hardwareLength = 20;
            }

            const double titleY = 22d;

            // Place the hardware label on the first baseline when it is just the label.
            var hardwareY = showTitle ? titleY + labelSpacing : titleY;

            // Reserve a separate column for the icon. Clip wide glyphs at the edges of the label area.
            var labelInset = isKey ? 8d : 9d;
            var labelLeft  = labelInset;

            if (settings.ShowIcon)
            {
                labelLeft = isKey ? 34d : 37d;
            }

            var labelWidth = width - labelLeft - labelInset;
            var titleX     = centerLabels ? labelLeft + labelWidth / 2 : labelLeft;

            var centerValue = !iconBesideValue && (isKey || !showGraph);
            var valueAnchor = centerValue ? "middle" : "start";
            var valueX      = labelInset;

            if (centerValue)
            {
                valueX = width / 2;
            }
            else if (iconBesideValue)
            {
                valueX = labelLeft;
            }

            const double graphLeft = 8d;

            var graphWidth  = width - 2 * graphLeft;
            var graphTop    = isKey ? 101d : 67d;
            var graphBottom = height - (isKey ? 11d : 9d);

            if (graphFocused)
            {
                graphTop = isKey ? 61d : 60d;

                if (isKey)
                {
                    graphBottom = height - 12d;
                }
            }

            var hiddenLabels = 2 - labelCount;
            var maximumSize  = isKey ? 31 + 6 * hiddenLabels : 28 + 5 * hiddenLabels;
            var minimumSize  = isKey ? 18 : 17;

            if (showGraph && graphFocused)
            {
                maximumSize = isKey ? 21 : 20;
                minimumSize = isKey ? 15 : 14;
            }
            else if (showGraph)
            {
                maximumSize = isKey ? 31 : 24;
            }

            var valueSize = GetAdaptiveFontSize(status, maximumSize, minimumSize);

            if (iconBesideValue)
            {
                // Estimate the width of the reading in the column beside the icon.
                var maxColumnSize = (int)(labelWidth / Math.Max(1, status.Length * 0.64));
                valueSize = Math.Min(valueSize, Math.Max(1, maxColumnSize));
            }

            double valueY;

            if (showGraph)
            {
                valueY = isKey ? 82d : 58d;

                if (graphFocused)
                {
                    valueY = isKey ? 55d : 54d;
                }

                // Give missing label rows to the graph. Keep the reading below an icon in the header.
                var lift = hiddenLabels * labelSpacing;

                if (settings.ShowIcon && !iconBesideValue)
                {
                    var minimumBaseline = iconTop + iconHeight + 0.8 * valueSize;
                    lift = Math.Clamp(valueY - minimumBaseline, 0, lift);
                }

                valueY   -= lift;
                graphTop -= lift;
            }
            else
            {
                // Center the reading in the space below the visible labels.
                var valueTop    = labelCount == 0 ? 8d : titleY + (labelCount - 1) * labelSpacing + 5d;
                var valueCenter = (valueTop + height - 8d) / 2;

                valueY = valueCenter + 0.35 * valueSize;
            }

            if (iconBesideValue)
            {
                iconTop = Math.Max(5d, valueY - 0.35 * valueSize - iconHeight / 2);
            }

            var builder = new StringBuilder(2048);

            builder.Append(CultureInfo.InvariantCulture, $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width:0}\" height=\"{height:0}\" viewBox=\"0 0 {width:0} {height:0}\">");
            builder.Append($"<rect width=\"100%\" height=\"100%\" rx=\"12\" fill=\"{settings.BackgroundColor}\"/>");
            builder.Append(CultureInfo.InvariantCulture, $"<path d=\"M0 0H{width:0}V3H0Z\" fill=\"{color}\"/>");

            if (settings.ShowIcon)
            {
                builder.Append(CultureInfo.InvariantCulture, $"<g transform=\"translate({iconLeft} {iconTop:0.#}) scale({iconScale})\" fill=\"none\" stroke=\"{color}\" stroke-width=\"2.4\" stroke-linecap=\"round\" stroke-linejoin=\"round\">{icon}</g>");
            }

            if (labelCount > 0)
            {
                var clipHeight = titleY + (labelCount - 1) * labelSpacing + 5d;

                builder.Append(CultureInfo.InvariantCulture, $"<defs><clipPath id=\"labels\"><rect x=\"{labelLeft:0.#}\" y=\"0\" width=\"{labelWidth:0.#}\" height=\"{clipHeight:0.#}\"/></clipPath></defs><g clip-path=\"url(#labels)\">");

                if (showTitle)
                {
                    builder.Append(CultureInfo.InvariantCulture, $"<text x=\"{titleX:0.#}\" y=\"{titleY:0.#}\" fill=\"{settings.ForegroundColor}\" font-family=\"Segoe UI,Arial\" font-size=\"{titleSize}\" font-weight=\"600\" text-anchor=\"{titleAnchor}\">{Escape(Trim(title, titleLength))}</text>");
                }

                if (showHardware)
                {
                    builder.Append(CultureInfo.InvariantCulture, $"<text x=\"{titleX:0.#}\" y=\"{hardwareY:0.#}\" fill=\"#8793A8\" font-family=\"Segoe UI,Arial\" font-size=\"9\" text-anchor=\"{titleAnchor}\">{Escape(Trim(hardware, hardwareLength))}</text>");
                }

                builder.Append("</g>");
            }

            builder.Append(CultureInfo.InvariantCulture, $"<text x=\"{valueX:0.#}\" y=\"{valueY:0.#}\" fill=\"{color}\" font-family=\"Segoe UI,Arial\" font-size=\"{valueSize}\" font-weight=\"700\" text-anchor=\"{valueAnchor}\">{Escape(status)}</text>");

            if (showGraph)
            {
                builder.Append($"<path d=\"{CreateGraphPath(context.History, settings, graphLeft, graphTop, graphWidth, graphBottom - graphTop)}\" fill=\"none\" stroke=\"{color}\" stroke-width=\"2.2\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>");
                builder.Append(CultureInfo.InvariantCulture, $"<line x1=\"{graphLeft:0.#}\" y1=\"{graphBottom:0.#}\" x2=\"{graphLeft + graphWidth:0.#}\" y2=\"{graphBottom:0.#}\" stroke=\"#FFFFFF\" stroke-opacity=\"0.1\"/>");
            }

            builder.Append("</svg>");

            return builder.ToString();
        }

        /// <summary>
        /// Determines the semantic status for a live value and configured thresholds.
        /// </summary>
        /// <param name="value">The live value.</param>
        /// <param name="settings">The action settings.</param>
        /// <returns>The calculated semantic status.</returns>
        internal static SensorVisualStatus GetThresholdStatus(double value, SensorActionSettings settings)
        {
            if (settings.InvertThresholds)
            {
                if (settings.CriticalThreshold.HasValue && value <= settings.CriticalThreshold.Value)
                {
                    return SensorVisualStatus.Critical;
                }

                if (settings.WarningThreshold.HasValue && value <= settings.WarningThreshold.Value)
                {
                    return SensorVisualStatus.Warning;
                }
            }
            else
            {
                if (settings.CriticalThreshold.HasValue && value >= settings.CriticalThreshold.Value)
                {
                    return SensorVisualStatus.Critical;
                }

                if (settings.WarningThreshold.HasValue && value >= settings.WarningThreshold.Value)
                {
                    return SensorVisualStatus.Warning;
                }
            }

            return SensorVisualStatus.Normal;
        }

        #endregion

        #region Private

        /// <summary>
        /// Produces an SVG path for a sensor-kind glyph.
        /// </summary>
        /// <param name="kind">The sensor kind.</param>
        /// <returns>The SVG path elements.</returns>
        private static string GetSensorIcon(SensorKind kind)
        {
            return kind switch
            {
                SensorKind.Temperature => "<path d=\"M12 3v11a6 6 0 1 0 8 5.7A6 6 0 0 0 17 14V3a2.5 2.5 0 0 0-5 0Z\"/><path d=\"M14.5 7v10\"/>",
                SensorKind.Fan         => "<circle cx=\"12\" cy=\"12\" r=\"2\"/><path d=\"M12 10c-2-7 6-7 5-2-.5 2-2 3-5 4M14 12c7-2 7 6 2 5-2-.5-3-2-4-5M12 14c2 7-6 7-5 2 .5-2 2-3 5-4M10 12c-7 2-7-6-2-5 2 .5 3 2 4 5\"/>",
                SensorKind.Voltage     => "<path d=\"M13 2 5 14h6l-1 8 9-13h-6Z\"/>",
                SensorKind.Power       => "<path d=\"M12 2v10\"/><path d=\"M6.3 5.8a8 8 0 1 0 11.4 0\"/>",
                SensorKind.Clock       => "<circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M12 7v5l3 2\"/>",
                SensorKind.Load        => "<path d=\"M4 19a8 8 0 1 1 16 0\"/><path d=\"m12 13 4-4\"/>",
                SensorKind.Throughput  => "<path d=\"M4 8h12M12 4l4 4-4 4M20 16H8M12 12l-4 4 4 4\"/>",
                SensorKind.Humidity    => "<path d=\"M12 2S6 10 6 15a6 6 0 0 0 12 0c0-5-6-13-6-13Z\"/>",
                _                      => "<path d=\"M3 15h4l3-8 4 12 3-8 2 4h2\"/>",
            };
        }

        /// <summary>
        /// Produces an SVG path for a non-value status glyph.
        /// </summary>
        /// <param name="status">The visual status.</param>
        /// <returns>The SVG path elements.</returns>
        private static string GetStatusIcon(SensorVisualStatus status)
        {
            return status switch
            {
                SensorVisualStatus.Connecting => "<path d=\"M20 12a8 8 0 1 1-2.3-5.7\"/><path d=\"M20 4v6h-6\"/>",
                SensorVisualStatus.Offline    => "<path d=\"M5 5l14 14M8.5 8.5A5 5 0 0 0 7 12v2M15.5 15.5A5 5 0 0 0 17 12v-2M7 18h10\"/>",
                _                             => "<circle cx=\"12\" cy=\"12\" r=\"9\"/><path d=\"M12 8v5M12 17h.01\"/>",
            };
        }

        /// <summary>
        /// Selects the active semantic color.
        /// </summary>
        /// <param name="context">The render context.</param>
        /// <returns>The CSS hexadecimal color.</returns>
        private static string GetStatusColor(SensorRenderContext context)
        {
            return context.Status switch
            {
                SensorVisualStatus.Warning  => context.Settings.WarningColor,
                SensorVisualStatus.Critical => context.Settings.CriticalColor,
                SensorVisualStatus.Offline  => "#697386",
                SensorVisualStatus.NoData   => "#697386",
                _                           => context.Settings.AccentColor,
            };
        }

        /// <summary>
        /// Formats a sensor value with adaptive precision.
        /// </summary>
        /// <param name="value">The sensor value.</param>
        /// <param name="unit">The sensor unit.</param>
        /// <param name="settings">The action settings.</param>
        /// <returns>The display value.</returns>
        private static string FormatValue(double value, string unit, SensorActionSettings settings)
        {
            var decimals = settings.DecimalPlaces >= 0
                ? settings.DecimalPlaces
                : Math.Abs(value) switch
                {
                    >= 1000 => 0,
                    >= 100  => 1,
                    >= 10   => 1,
                    _       => 2,
                };

            var result = value.ToString($"F{decimals}", CultureInfo.CurrentCulture);

            if (settings.ShowUnit && !string.IsNullOrWhiteSpace(unit))
            {
                result += unit is "%" or "°C" or "°F" ? unit : " " + unit;
            }

            return result;
        }

        /// <summary>
        /// Calculates an adaptive font size for a rendered text length.
        /// </summary>
        /// <param name="text">The displayed text.</param>
        /// <param name="maximum">The maximum font size.</param>
        /// <param name="minimum">The minimum font size.</param>
        /// <returns>The selected font size.</returns>
        private static int GetAdaptiveFontSize(string text, int maximum, int minimum)
        {
            return Math.Clamp(maximum - Math.Max(0, text.Length - 6) * 2, minimum, maximum);
        }

        /// <summary>
        /// Creates a scaled graph path from historical values.
        /// </summary>
        /// <param name="values">The historical values.</param>
        /// <param name="settings">The action settings.</param>
        /// <param name="left">The graph left edge.</param>
        /// <param name="top">The graph top edge.</param>
        /// <param name="width">The graph width.</param>
        /// <param name="height">The graph height.</param>
        /// <returns>The SVG path data.</returns>
        private static string CreateGraphPath(
            IReadOnlyList<double> values,
            SensorActionSettings settings,
            double left,
            double top,
            double width,
            double height)
        {
            var minimum = settings.GraphMinimum ?? values.Min();
            var maximum = settings.GraphMaximum ?? values.Max();

            if (maximum <= minimum)
            {
                var padding = Math.Max(Math.Abs(minimum) * 0.05, 1);

                minimum -= padding;
                maximum += padding;
            }

            var builder = new StringBuilder(values.Count * 16);

            if (values.Count == 1)
            {
                var normalized = Math.Clamp((values[0] - minimum) / (maximum - minimum), 0, 1);
                var y = top + height - normalized * height;

                builder.Append(
                    CultureInfo.InvariantCulture,
                    $"M{left:0.##} {y:0.##}L{left + width:0.##} {y:0.##}");

                return builder.ToString();
            }

            for (int index = 0; index < values.Count; index++)
            {
                var x          = left + width * index / Math.Max(1, values.Count - 1);
                var normalized = Math.Clamp((values[index] - minimum) / (maximum - minimum), 0, 1);
                var y          = top + height - normalized * height;

                builder.Append(CultureInfo.InvariantCulture, $"{(index == 0 ? 'M' : 'L')}{x:0.##} {y:0.##}");
            }

            return builder.ToString();
        }

        /// <summary>
        /// Truncates text to fit the selected surface.
        /// </summary>
        /// <param name="value">The source text.</param>
        /// <param name="maximumLength">The maximum character count.</param>
        /// <returns>The fitted text.</returns>
        private static string Trim(string value, int maximumLength)
        {
            if (string.IsNullOrEmpty(value) || value.Length <= maximumLength)
            {
                return value ?? string.Empty;
            }

            return value[..(maximumLength - 1)] + "…";
        }

        /// <summary>
        /// Escapes text embedded in XML markup.
        /// </summary>
        /// <param name="value">The source text.</param>
        /// <returns>The XML-safe text.</returns>
        private static string Escape(string value)
        {
            return WebUtility.HtmlEncode(value ?? string.Empty);
        }

        #endregion
    }
}
