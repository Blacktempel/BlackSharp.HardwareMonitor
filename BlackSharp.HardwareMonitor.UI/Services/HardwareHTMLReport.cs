// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitor.Localization;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using System.Text;
using System.Text.Encodings.Web;
using LanguageResources = BlackSharp.HardwareMonitor.Localization.Resources.Resources;

namespace BlackSharp.HardwareMonitor.UI.Services
{
    /// <summary>
    /// Formats a text report as a standalone HTML document with searchable hardware sections.
    /// </summary>
    internal static class HardwareHTMLReport
    {
        #region Fields

        private const string TemplateResourceName = "HardwareHTMLReport.html";

        /// <summary>
        /// Marks the insertion point for the report sections in the embedded template.
        /// </summary>
        private const string ReportMarker = "{{REPORT}}";

        /// <summary>
        /// Stores the HTML template shared by all exports.
        /// </summary>
        private static readonly string s_template = ReadTemplate();

        #endregion

        #region Internal

        /// <summary>
        /// Encodes the complete report text in collapsible sections.
        /// </summary>
        /// <param name="reportText">The text written to the corresponding TXT file.</param>
        /// <returns>The standalone HTML document.</returns>
        /// <exception cref="ArgumentNullException">The report text is null.</exception>
        internal static string Build(string reportText)
        {
            ArgumentNullException.ThrowIfNull(reportText);

            var encoder  = HtmlEncoder.Default;

            var template = s_template
                .Replace("{{LANG}}",        encoder.Encode(Culture.GetCurrent().Name))
                .Replace("{{REPORTTITLE}}", encoder.Encode(LanguageResources.ExportHTMLFullReport))
                .Replace("{{CATEGORIES}}",  encoder.Encode(LanguageResources.SettingsHardwareCategoriesHeader))
                .Replace("{{SEARCH}}",      encoder.Encode(LanguageResources.ExportHTMLSearchPlaceholder))
                .Replace("{{EMPTY}}",       encoder.Encode(LanguageResources.ExportHTMLNoResults))
                .Replace("{{EXPAND}}",      encoder.Encode(LanguageResources.ExportHTMLExpandAll))
                .Replace("{{COLLAPSE}}",    encoder.Encode(LanguageResources.ExportHTMLCollapseAll))
                .Replace("{{TEXT}}",        encoder.Encode(LanguageResources.ExportHTMLRawText))
                .Replace("{{INFORMATION}}", encoder.Encode(LanguageResources.InformationGroupName))
                .Replace("{{SENSORS}}",     encoder.Encode(LanguageResources.SettingsSensorsCategoryHeader))
                .Replace("{{STATE}}",       encoder.Encode(LanguageResources.HardwareStateGroupName))
                .Replace("{{CONTROLS}}",    encoder.Encode(LanguageResources.ExportHTMLControls))
                .Replace("{{DETAILS}}",     encoder.Encode(LanguageResources.ExportHTMLDetails));

            var marker = template.IndexOf(ReportMarker, StringComparison.Ordinal);
            var result = new StringBuilder(template.Length + reportText.Length);

            using var writer = new StringWriter(result);

            writer.Write(template.AsSpan(0, marker));
            WriteSections(writer, reportText);
            writer.Write(template.AsSpan(marker + ReportMarker.Length));

            return result.ToString();
        }

        #endregion

        #region Private

        /// <summary>
        /// Loads the embedded HTML template.
        /// </summary>
        /// <returns>The template text.</returns>
        /// <exception cref="InvalidOperationException">The resource or its report marker is missing.</exception>
        private static string ReadTemplate()
        {
            var type = typeof(HardwareHTMLReport);

            using var stream = type.Assembly.GetManifestResourceStream(type, TemplateResourceName)
                ?? throw new InvalidOperationException("The HTML report template is missing.");

            using var reader = new StreamReader(stream);
            var template     = reader.ReadToEnd();

            if (!template.Contains(ReportMarker, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The HTML report template has no report marker.");
            }

            return template;
        }

        /// <summary>
        /// Splits the report at device and diagnostic headings. Retains the original line endings.
        /// </summary>
        /// <param name="writer">The destination for the HTML sections.</param>
        /// <param name="reportText">The complete text report.</param>
        private static void WriteSections(TextWriter writer, string reportText)
        {
            const string HardwarePrefix = "Hardware: ";

            int  start          = 0;
            int  offset         = 0;
            int  separatorStart = -1;

            bool readingHeader  = false;
            var  title          = LanguageResources.ExportHTMLFullReport;
            var  kind           = string.Empty;
            var  id             = string.Empty;

            // Read each report line. Write the preceding section at each recognized heading.
            while (offset < reportText.Length)
            {
                var line   = reportText.AsSpan(offset);
                var length = line.IndexOfAny('\r', '\n');

                if (length >= 0)
                {
                    line = line[..length];
                }

                // The separator and the optional SMBIOS banner introduce the next device.
                if (line.Length == 80 && line.Trim('=').IsEmpty)
                {
                    if (separatorStart < 0)
                    {
                        separatorStart = offset;
                    }
                }
                else if (!line.IsEmpty && !(separatorStart >= 0 && line[0] == '=' && line.Trim('=').Trim().SequenceEqual("SMBIOS")))
                {
                    var hardware = line.StartsWith(HardwarePrefix, StringComparison.Ordinal);

                    if (hardware || line is "ExecutionContext" or "HAWK" or "HardwareMonitorDiagnostics" or "ProviderDiagnostics"
                        or "SMBIOS" or "HardwareMonitorServiceConfiguration" or "HardwareMonitorClientConfiguration")
                    {
                        var boundary = hardware && separatorStart >= 0 ? separatorStart : offset;

                        if (boundary > start)
                        {
                            WriteSection(writer, reportText, start, boundary - start, title, kind, id);
                        }

                        start         = boundary;
                        title         = hardware ? line[HardwarePrefix.Length..].ToString() : line.ToString();
                        kind          = hardware ? nameof(HardwareKind.Unknown)
                                      : line is "SMBIOS" ? nameof(HardwareKind.Firmware)
                                      : string.Empty;
                        id            = string.Empty;
                        readingHeader = hardware;
                    }
                    else if (readingHeader)
                    {
                        var field = line.TrimStart();

                        if (field.StartsWith("HardwareType: ", StringComparison.Ordinal))
                        {
                            kind          = field["HardwareType: ".Length..].Trim().ToString();
                            readingHeader = false;
                        }
                        else if (id.Length == 0 && field.StartsWith("ID: ", StringComparison.Ordinal))
                        {
                            id = field["ID: ".Length..].ToString();
                        }
                    }

                    separatorStart = -1;
                }

                offset += line.Length;

                if (offset < reportText.Length && reportText[offset] == '\r')
                {
                    ++offset;
                }

                if (offset < reportText.Length && reportText[offset] == '\n')
                {
                    ++offset;
                }
            }

            WriteSection(writer, reportText, start, offset - start, title, kind, id);
        }

        /// <summary>
        /// Writes one section with its category and exact text.
        /// </summary>
        /// <param name="writer">The destination for the HTML section.</param>
        /// <param name="reportText">The original report.</param>
        /// <param name="start">The first character in the section.</param>
        /// <param name="length">The number of characters in the section.</param>
        /// <param name="title">The device name or diagnostic heading.</param>
        /// <param name="kind">The hardware type. An empty value identifies diagnostics.</param>
        /// <param name="id">The hardware ID, if present.</param>
        private static void WriteSection(TextWriter writer, string reportText, int start, int length, string title, string kind, string id)
        {
            var encoder = HtmlEncoder.Default;
            var label   = LanguageResources.SettingsDiagnosticsCategoryHeader;

            if (kind.Length != 0)
            {
                label = Enum.TryParse<HardwareKind>(kind, out var hardwareKind) && Enum.IsDefined(hardwareKind)
                    ? HardwareMonitorTranslation.GetHardwareKindName(hardwareKind)
                    : kind;
            }

            writer.Write("<details data-kind=\"");
            encoder.Encode(writer, kind);
            writer.Write("\" data-label=\"");
            encoder.Encode(writer, label);
            writer.Write("\"><summary><span><strong>");
            encoder.Encode(writer, title);
            writer.Write("</strong><small>");
            encoder.Encode(writer, id.Length == 0 ? label : label + " · " + id);
            writer.Write("</small></span></summary><pre><span>");
            encoder.Encode(writer, reportText, start, length);
            writer.Write("</span></pre></details>");
        }

        #endregion
    }
}
