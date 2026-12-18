using System;
using System.Drawing;
using System.Windows.Forms;

namespace Taskinator
{
    internal static class TagPalette
    {
        public const int DefaultIndex = 12;
        private const int SwatchSize = 10;
        internal const int TextInset = SwatchSize + 5;
        private const TextFormatFlags LabelFlags = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter |
            TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

        public static readonly Color[] Colors =
        {
            Color.Black, Color.Maroon, Color.Green, Color.Olive,
            Color.Navy, Color.Purple, Color.Teal, Color.Silver,
            Color.Gray, Color.Red, Color.Lime, Color.Yellow,
            Color.Blue, Color.Fuchsia, Color.Aqua, Color.White
        };

        private static readonly TextId[] ColorNameKeys =
        {
            TextId.Black, TextId.Maroon, TextId.Green, TextId.Olive,
            TextId.Navy, TextId.Purple, TextId.Teal, TextId.Silver,
            TextId.Gray, TextId.Red, TextId.Lime, TextId.Yellow,
            TextId.Blue, TextId.Magenta, TextId.Aqua, TextId.White
        };

        // Returns the localized names of the colors in the palette.
        public static string[] GetColorNames()
        {
            return Array.ConvertAll(ColorNameKeys, L10n.Get);
        }

        // Returns the localized label for a palette index.
        public static string GetColorName(int index)
        {
            return L10n.Get(ColorNameKeys[index]);
        }

        // Normalizes an out-of-range palette index.
        public static int ValidIndex(int index)
        {
            return HasColor(index) ? index : DefaultIndex;
        }

        // Checks whether the index represents a visible color.
        public static bool HasColor(int index)
        {
            return index >= 0 && index < Colors.Length;
        }

        // Draws the color swatch and returns the bounds available for the tag text.
        public static Rectangle DrawSwatch(Graphics graphics, Rectangle bounds, int index)
        {
            Rectangle swatch = new Rectangle(bounds.Left, bounds.Top + (bounds.Height - SwatchSize) / 2, SwatchSize, SwatchSize);
            using (SolidBrush brush = new SolidBrush(Colors[ValidIndex(index)]))
            {
                graphics.FillRectangle(brush, swatch);
            }
            graphics.DrawRectangle(SystemPens.ControlDarkDark, swatch.Left, swatch.Top, SwatchSize - 1, SwatchSize - 1);
            return Rectangle.FromLTRB(bounds.Left + TextInset, bounds.Top, bounds.Right, bounds.Bottom);
        }

        // Measures the width needed for a tag's text and swatch.
        public static int MeasureTag(Graphics graphics, TodoTag tag, Font font)
        {
            return TextInset + TextRenderer.MeasureText(graphics, tag.ToString(), font,
                new Size(int.MaxValue, int.MaxValue), LabelFlags).Width;
        }

        // Draws a tag with its swatch and label.
        public static void DrawTag(Graphics graphics, TodoTag tag, Font font, Rectangle bounds,
            Color textColor, Color background, bool useTagColor = true)
        {
            Rectangle textBounds = DrawSwatch(graphics, bounds, tag.ColorIndex);
            DrawColoredText(graphics, tag.ToString(), font, textBounds,
                useTagColor ? ValidIndex(tag.ColorIndex) : -1, textColor, background, LabelFlags,
                useBlackBackgroundForBrightColors: true);
        }

        // Draws text in the selected palette color with contrast adjustments for readability.
        public static void DrawColoredText(Graphics graphics, string text, Font font, Rectangle bounds,
            int index, Color defaultColor, Color background, TextFormatFlags flags, bool useBlackBackgroundForBrightColors = false)
        {
            if (!HasColor(index) || SystemInformation.HighContrast)
            {
                TextRenderer.DrawText(graphics, text, font, bounds, defaultColor, flags);
                return;
            }

            Color color = Colors[index];
            Color textBackground = GetTextBackground(color, background, useBlackBackgroundForBrightColors);
            if (!textBackground.IsEmpty)
            {
                TextRenderer.DrawText(graphics, text, font, bounds, color, textBackground, flags);
            }
            else
            {
                TextRenderer.DrawText(graphics, text, font, bounds, color, flags);
            }
        }

        internal static Color GetTextBackground(Color color, Color background, bool useBlackBackgroundForBrightColors)
        {
            bool needsDarkBackground =
                (useBlackBackgroundForBrightColors && (color == Color.Lime || color == Color.Yellow || color == Color.Aqua)) ||
                (color == Color.White && 1.05 / (GetLuminance(background) + 0.05) < 4.5);
            return needsDarkBackground ? Color.Black : Color.Empty;
        }

        // Calculates relative luminance from the color's linear RGB components.
        private static double GetLuminance(Color color)
        {
            return 0.2126 * Linearize(color.R) + 0.7152 * Linearize(color.G) + 0.0722 * Linearize(color.B);
        }

        // Converts one sRGB component to linear light.
        private static double Linearize(byte component)
        {
            double value = component / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
    }
}
