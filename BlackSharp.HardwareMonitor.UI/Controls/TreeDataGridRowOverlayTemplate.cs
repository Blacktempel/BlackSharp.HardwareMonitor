// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Styling;

namespace BlackSharp.HardwareMonitor.UI.Controls
{
    /// <summary>
    /// Adds a non-interactive overlay to a tree grid row's existing control template.
    /// </summary>
    public sealed class TreeDataGridRowOverlayTemplate : IControlTemplate
    {
        #region Properties

        /// <summary>
        /// Gets or sets the theme that supplies the underlying row template.
        /// </summary>
        public ControlTheme BaseTheme { get; set; }

        /// <summary>
        /// Gets or sets the template for the overlay content.
        /// </summary>
        public IDataTemplate OverlayTemplate { get; set; }

        #endregion

        #region Public

        /// <inheritdoc/>
        public TemplateResult<Control> Build(TemplatedControl control)
        {
            var setter = BaseTheme?.Setters.OfType<Setter>()
                .FirstOrDefault(candidate => candidate.Property == TemplatedControl.TemplateProperty);

            if (setter?.Value is not IControlTemplate rowTemplate
             || rowTemplate.Build(control) is not { Result: { } rowContent } row)
            {
                return null;
            }

            var overlay = new ContentPresenter
            {
                ContentTemplate  = OverlayTemplate,
                IsHitTestVisible = false,
            };

            overlay.Bind(ContentPresenter.ContentProperty, new TemplateBinding(StyledElement.DataContextProperty));

            // Preserve the row template's namescope, including its cells presenter.
            return new TemplateResult<Control>(new OverlayPanel(rowContent, overlay), row.NameScope);
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Measures an overlay against the width of the underlying row content.
        /// </summary>
        private sealed class OverlayPanel : Panel
        {
            #region Constructor

            /// <summary>
            /// Adds the row content and overlay in drawing order.
            /// </summary>
            /// <param name="rowContent">The underlying row template content.</param>
            /// <param name="overlay">The content drawn over the row.</param>
            public OverlayPanel(Control rowContent, Control overlay)
            {
                _rowContent = rowContent;
                _overlay    = overlay;

                Children.Add(rowContent);
                Children.Add(overlay);
            }

            #endregion

            #region Fields

            /// <summary>
            /// Contains the underlying row template content.
            /// </summary>
            private readonly Control _rowContent;

            /// <summary>
            /// Contains the overlay content.
            /// </summary>
            private readonly Control _overlay;

            #endregion

            #region Protected

            /// <inheritdoc/>
            protected override Size MeasureOverride(Size availableSize)
            {
                _rowContent.Measure(availableSize);

                var rowSize = _rowContent.DesiredSize;
                var width   = double.IsFinite(availableSize.Width) ? availableSize.Width : rowSize.Width;

                // The overlay contributes height; the cells determine the row's desired width.
                _overlay.Measure(new Size(width, availableSize.Height));

                return new Size(rowSize.Width, Math.Max(rowSize.Height, _overlay.DesiredSize.Height));
            }

            /// <inheritdoc/>
            protected override Size ArrangeOverride(Size finalSize)
            {
                var bounds = new Rect(finalSize);

                _rowContent.Arrange(bounds);
                _overlay.Arrange(bounds);

                return finalSize;
            }

            #endregion
        }

        #endregion
    }
}
