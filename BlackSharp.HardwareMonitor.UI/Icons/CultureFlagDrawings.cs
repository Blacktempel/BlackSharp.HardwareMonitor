// SPDX-License-Identifier: MPL-2.0

using Avalonia;
using Avalonia.Media;

namespace BlackSharp.HardwareMonitor.UI.Icons
{
    /// <summary>
    /// Draws the language-selector flags from simple, locally defined shapes.
    /// Coordinates use a common 64 by 48 canvas, scaled by the consuming image control.
    /// </summary>
    internal static class CultureFlagDrawings
    {
        #region Public

        /// <summary>
        /// Creates the flag for a supported region, or returns null for an unknown region.
        /// </summary>
        public static DrawingImage Create(string regionCode)
        {
            var drawing = new DrawingGroup();

            switch (regionCode.ToLowerInvariant())
            {
                case "us": DrawUnitedStates(drawing); break;
                case "de": Bands           (drawing, "#000000", "#DD0000", "#FFCE00"); break;
                case "cz": DrawCzechia     (drawing); break;
                case "dk": NordicCross     (drawing, "#C8102E", "#FFFFFF"); break;
                case "es": DrawSpain       (drawing); break;
                case "fi": DrawFinland     (drawing); break;
                case "fr": VerticalBands   (drawing, "#0055A4", "#FFFFFF", "#EF4135"); break;
                case "id": Bands           (drawing, "#CE1126", "#FFFFFF"); break;
                case "it": VerticalBands   (drawing, "#009246", "#FFFFFF", "#CE2B37"); break;
                case "jp": DrawJapan       (drawing); break;
                case "kr": DrawSouthKorea  (drawing); break;
                case "no": DrawNorway      (drawing); break;
                case "nl": Bands           (drawing, "#AE1C28", "#FFFFFF", "#21468B"); break;
                case "pl": Bands           (drawing, "#FFFFFF", "#DC143C"); break;
                case "pt": DrawPortugal    (drawing); break;
                case "ro": VerticalBands   (drawing, "#002B7F", "#FCD116", "#CE1126"); break;
                case "ru": Bands           (drawing, "#FFFFFF", "#0039A6", "#D52B1E"); break;
                case "se": NordicCross     (drawing, "#006AA7", "#FECC00"); break;
                case "th": DrawThailand    (drawing); break;
                case "tr": DrawTurkey      (drawing); break;
                case "ua": Bands           (drawing, "#0057B7", "#FFD700"); break;
                case "vn": DrawVietnam     (drawing); break;
                case "cn": DrawChina       (drawing); break;
                case "tw": DrawTaiwan      (drawing); break;
                default: return null;
            }

            return new DrawingImage { Drawing = drawing };
        }

        #endregion

        #region Private

        /// <summary>
        /// Draws equally sized horizontal color bands.
        /// </summary>
        private static void Bands(DrawingGroup drawing, params string[] colors)
        {
            var bandHeight = 48d / colors.Length;

            for (int index = 0; index < colors.Length; ++index)
            {
                Rect(drawing, colors[index], 0, index * bandHeight, 64, bandHeight);
            }
        }

        /// <summary>
        /// Draws equally sized vertical color bands.
        /// </summary>
        private static void VerticalBands(DrawingGroup drawing, params string[] colors)
        {
            var bandWidth = 64d / colors.Length;

            for (int index = 0; index < colors.Length; ++index)
            {
                Rect(drawing, colors[index], index * bandWidth, 0, bandWidth, 48);
            }
        }

        /// <summary>
        /// Draws a Nordic cross at the same location for the supported designs.
        /// </summary>
        private static void NordicCross(DrawingGroup drawing, string field, string cross)
        {
            Rect(drawing, field,  0,  0, 64, 48);
            Rect(drawing, cross, 18,  0,  8, 48);
            Rect(drawing, cross,  0, 20, 64,  8);
        }

        /// <summary>
        /// Draws the Czech blue hoist wedge over the white and red halves.
        /// </summary>
        private static void DrawCzechia(DrawingGroup drawing)
        {
            Bands(drawing, "#FFFFFF", "#D7141A");
            Polygon(drawing, "#11457E", new Point(0, 0), new Point(32, 24), new Point(0, 48));
        }

        /// <summary>
        /// Draws the Spanish three-band flag and a small original coat-of-arms glyph.
        /// </summary>
        private static void DrawSpain(DrawingGroup drawing)
        {
            Rect(drawing, "#AA151B",  0,  0, 64, 48);
            Rect(drawing, "#F1BF00",  0, 12, 64, 24);
            Rect(drawing, "#AA151B", 22, 18, 10, 13);
            Rect(drawing, "#FFFFFF", 23, 19,  8,  9);
            Rect(drawing, "#AA151B", 26, 19,  2,  9);
            Rect(drawing, "#F1BF00", 21, 16, 12,  2);
            Rect(drawing, "#F1BF00", 24, 14,  6,  2);

            Polygon(drawing, "#F1BF00", new Point(22, 31), new Point(32, 31), new Point(27, 34));
        }

        /// <summary>
        /// Draws the Finnish cross with its wider official-style proportions.
        /// </summary>
        private static void DrawFinland(DrawingGroup drawing)
        {
            Rect(drawing, "#FFFFFF",  0,  0, 64, 48);
            Rect(drawing, "#002F6C", 19,  0,  9, 48);
            Rect(drawing, "#002F6C",  0, 19, 64, 10);
        }

        /// <summary>
        /// Draws Japan's centered red disc.
        /// </summary>
        private static void DrawJapan(DrawingGroup drawing)
        {
            Rect(drawing, "#FFFFFF", 0, 0, 64, 48);

            Circle(drawing, "#BC002D", 32, 24, 14);
        }

        /// <summary>
        /// Draws the Norwegian bordered cross.
        /// </summary>
        private static void DrawNorway(DrawingGroup drawing)
        {
            NordicCross(drawing, "#BA0C2F", "#FFFFFF");

            Rect(drawing, "#00205B", 20,  0,  4, 48);
            Rect(drawing, "#00205B",  0, 22, 64,  4);
        }

        /// <summary>
        /// Draws Portugal's split field, armillary ring and simplified shield.
        /// </summary>
        private static void DrawPortugal(DrawingGroup drawing)
        {
            Rect(drawing, "#006600",  0, 0, 26, 48);
            Rect(drawing, "#FF0000", 26, 0, 38, 48);

            Circle(drawing, "#FFCC00", 26, 24, 15);
            Circle(drawing, "#006600", 26, 24, 12);

            Rect(drawing, "#FFCC00", 12, 22, 28,  4);
            Rect(drawing, "#FFCC00", 24,  9,  4, 30);

            Circle(drawing, "#FFCC00", 26, 24, 11);
            Circle(drawing, "#FFFFFF", 26, 24,  8);

            Rect(drawing, "#D40000", 20, 17, 12, 14);
            Rect(drawing, "#FFFFFF", 22, 18,  8, 11);

            Circle(drawing, "#003399", 26  , 20, 1.2);
            Circle(drawing, "#003399", 23.5, 23, 1.2);
            Circle(drawing, "#003399", 28.5, 23, 1.2);
            Circle(drawing, "#003399", 24  , 26, 1.2);
            Circle(drawing, "#003399", 28  , 26, 1.2);
        }

        /// <summary>
        /// Draws the South Korean taegeuk and four corner trigrams.
        /// </summary>
        private static void DrawSouthKorea(DrawingGroup drawing)
        {
            Rect(drawing, "#FFFFFF", 0, 0, 64, 48);

            Circle(drawing, "#CD2E3A", 32, 24, 11);

            Ellipse(drawing, "#0047A0", 21, 24, 22, 11);

            Circle(drawing, "#0047A0", 37.5, 24, 5.5);
            Circle(drawing, "#CD2E3A", 26.5, 24, 5.5);

            for (int row = 0; row < 3; ++row)
            {
                Rect(drawing, "#000000",  6,  8 + row * 3.5, 12, 2);
                Rect(drawing, "#000000", 46, 30 + row * 3.5,  5, 2);
                Rect(drawing, "#000000", 53, 30 + row * 3.5,  5, 2);
                Rect(drawing, "#000000",  6, 30 + row * 3.5, row == 1 ? 12 : 5, 2);
                Rect(drawing, "#000000", 46,  8 + row * 3.5, row == 1 ? 12 : 5, 2);
            }

            Rect(drawing, "#000000", 13, 30, 5, 2);
            Rect(drawing, "#000000", 13, 37, 5, 2);
            Rect(drawing, "#000000", 53,  8, 5, 2);
            Rect(drawing, "#000000", 53, 15, 5, 2);
        }

        /// <summary>
        /// Draws Thailand's five bands with a double-width blue center.
        /// </summary>
        private static void DrawThailand(DrawingGroup drawing)
        {
            Rect(drawing, "#A51931", 0,  0, 64, 48);
            Rect(drawing, "#FFFFFF", 0,  8, 64, 32);
            Rect(drawing, "#2D2A4A", 0, 16, 64, 16);
        }

        /// <summary>
        /// Draws Turkey's crescent and star.
        /// </summary>
        private static void DrawTurkey(DrawingGroup drawing)
        {
            Rect(drawing, "#E30A17", 0, 0, 64, 48);

            Circle(drawing, "#FFFFFF", 26, 24, 13);
            Circle(drawing, "#E30A17", 31, 24, 10);

            Star(drawing, "#FFFFFF", 42, 24, 6, 2.5);
        }

        /// <summary>
        /// Draws Vietnam's central five-point star.
        /// </summary>
        private static void DrawVietnam(DrawingGroup drawing)
        {
            Rect(drawing, "#DA251D", 0, 0, 64, 48);

            Star(drawing, "#FFFF00", 32, 24, 16, 6.5);
        }

        /// <summary>
        /// Draws China's large star and four smaller stars.
        /// </summary>
        private static void DrawChina(DrawingGroup drawing)
        {
            Rect(drawing, "#DE2910", 0, 0, 64, 48);

            Star(drawing, "#FFDE00", 14, 13, 7  , 2.8);
            Star(drawing, "#FFDE00", 27,  7, 2.5, 1  );
            Star(drawing, "#FFDE00", 32, 13, 2.5, 1  );
            Star(drawing, "#FFDE00", 32, 21, 2.5, 1  );
            Star(drawing, "#FFDE00", 27, 27, 2.5, 1  );
        }

        /// <summary>
        /// Draws Taiwan's canton and twelve-ray sun.
        /// </summary>
        private static void DrawTaiwan(DrawingGroup drawing)
        {
            Rect(drawing, "#FE0000", 0, 0, 64, 48);
            Rect(drawing, "#000095", 0, 0, 32, 24);

            for (int ray = 0; ray < 12; ++ray)
            {
                var angle = ray * Math.PI / 6;

                var first = angle - 0.13;
                var last = angle + 0.13;

                Polygon(drawing, "#FFFFFF",
                    new Point(16 + Math.Cos(first) * 8, 12 + Math.Sin(first) * 8),
                    new Point(16 + Math.Cos(angle) * 11, 12 + Math.Sin(angle) * 11),
                    new Point(16 + Math.Cos(last) * 8, 12 + Math.Sin(last) * 8));
            }

            Circle(drawing, "#000095", 16, 12, 7.5);
            Circle(drawing, "#FFFFFF", 16, 12, 6.5);
        }

        /// <summary>
        /// Draws the American stripes and 50 small canton stars.
        /// </summary>
        private static void DrawUnitedStates(DrawingGroup drawing)
        {
            Rect(drawing, "#FFFFFF", 0, 0, 64, 48);

            for (int stripe = 0; stripe < 13; stripe += 2)
            {
                Rect(drawing, "#B22234", 0, stripe * 48d / 13, 64, 48d / 13);
            }

            Rect(drawing, "#3C3B6E", 0, 0, 26, 48d * 7 / 13);

            for (int row = 0; row < 9; ++row)
            {
                var columns = row % 2 == 0 ? 6 : 5;

                for (int column = 0; column < columns; ++column)
                {
                    var x = row % 2 == 0 ? 2.4 + column * 4.2 : 4.5 + column * 4.2;

                    Star(drawing, "#FFFFFF", x, 1.9 + row * 2.9, 0.9, 0.4);
                }
            }
        }

        /// <summary>
        /// Adds a filled rectangle.
        /// </summary>
        private static void Rect(DrawingGroup drawing, string color, double x, double y, double width, double height)
        {
            drawing.Children.Add(new GeometryDrawing
            {
                Brush    = new SolidColorBrush(Color.Parse(color)),
                Geometry = new RectangleGeometry(new Rect(x, y, width, height))
            });
        }

        /// <summary>
        /// Adds a filled circle.
        /// </summary>
        private static void Circle(DrawingGroup drawing, string color, double x, double y, double radius)
        {
            Ellipse(drawing, color, x - radius, y - radius, radius * 2, radius * 2);
        }

        /// <summary>
        /// Adds a filled ellipse.
        /// </summary>
        private static void Ellipse(DrawingGroup drawing, string color, double x, double y, double width, double height)
        {
            drawing.Children.Add(new GeometryDrawing
            {
                Brush    = new SolidColorBrush(Color.Parse(color)),
                Geometry = new EllipseGeometry(new Rect(x, y, width, height))
            });
        }

        /// <summary>
        /// Adds a closed polygon from independently defined points.
        /// </summary>
        private static void Polygon(DrawingGroup drawing, string color, params Point[] points)
        {
            var geometry = new StreamGeometry();

            using (var context = geometry.Open())
            {
                context.BeginFigure(points[0], true);

                // Add an edge to each remaining point in polygon order.
                for (int index = 1; index < points.Length; ++index)
                {
                    context.LineTo(points[index]);
                }

                context.EndFigure(true);
            }

            drawing.Children.Add(new GeometryDrawing
            {
                Brush    = new SolidColorBrush(Color.Parse(color)),
                Geometry = geometry
            });
        }

        /// <summary>
        /// Draws a five-point star as a locally calculated polygon.
        /// </summary>
        private static void Star(DrawingGroup drawing, string color, double x, double y, double outerRadius, double innerRadius)
        {
            var points = new Point[10];

            // Alternate the outer and inner radii for the star's vertices.
            for (int index = 0; index < points.Length; ++index)
            {
                var angle = -Math.PI / 2 + index * Math.PI / 5;

                var radius = index % 2 == 0 ? outerRadius : innerRadius;

                points[index] = new Point(x + Math.Cos(angle) * radius, y + Math.Sin(angle) * radius);
            }

            Polygon(drawing, color, points);
        }

        #endregion
    }
}
