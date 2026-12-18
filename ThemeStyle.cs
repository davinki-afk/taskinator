using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Taskinator
{
    internal sealed class ThemeStyle
    {
        internal const string DefaultKey = "office-blue";
        internal const int CompositedWindowStyle = 0x02000000; // WS_EX_COMPOSITED
        private const int DefaultIndex = 1;

        internal static readonly Color Selection = Color.FromArgb(255, 224, 157);
        internal static readonly Color SelectionBorder = Color.FromArgb(178, 121, 42);
        internal static readonly Font OfficeButtonFont = new Font("Tahoma", 8F);
        private static readonly Color ActiveButtonBorder = Color.FromArgb(23, 28, 121);

        private static readonly ThemeStyle[] Themes =
        {
            new ThemeStyle("system", TextId.ThemeSystem, 0, 0, 0, 0, 0, 0),
            new ThemeStyle(DefaultKey, TextId.ThemeOfficeBlue,
                0xDEE8F5, 0xF5F9FF, 0xB6CDEA, 0x7B9BC5, 0x233B5D, 0xEDF4FC),
            new ThemeStyle("office-silver", TextId.ThemeOfficeSilver,
                0xE8E7EF, 0xFBFAFD, 0xC9C8DA, 0x918DA8, 0x38354B, 0xF4F3F8),
            new ThemeStyle("office-olive", TextId.ThemeOfficeOlive,
                0xE7EAD9, 0xF8FAF0, 0xC6D1AB, 0x879669, 0x384629, 0xF2F5E9)
        };

        private static ThemeStyle selected = Themes[DefaultIndex];

        // Creates a theme palette from its identifier and RGB color values.
        private ThemeStyle(string key, TextId name, int surface, int light, int shade, int border, int ink, int button)
        {
            Key = key;
            Name = name;
            Surface = FromRgb(surface);
            Light = FromRgb(light);
            Shade = FromRgb(shade);
            Border = FromRgb(border);
            Ink = FromRgb(ink);
            ButtonFace = FromRgb(button);
            DisabledButtonInk = Blend(Ink, Surface, 0.6F);
            disabledButtonBorder = Blend(Border, Surface, 0.4F);
            disabledButtonFace = Blend(Surface, Border, 0.10F);
        }

        private readonly string Key;
        private readonly TextId Name;
        internal readonly Color Surface;
        internal readonly Color Light;
        internal readonly Color Shade;
        internal readonly Color Border;
        internal readonly Color Ink;
        internal readonly Color DisabledButtonInk;
        private readonly Color ButtonFace;
        private readonly Color disabledButtonBorder;
        private readonly Color disabledButtonFace;

        internal static ThemeStyle Current
        {
            get { return selected == Themes[0] || SystemInformation.HighContrast ? null : selected; }
        }

        // Finds the index of a theme by its saved key.
        internal static int GetIndex(string key)
        {
            int index = Array.FindIndex(Themes, theme => theme.Key == key);
            return index < 0 ? DefaultIndex : index;
        }

        // Returns the saved key for a theme index.
        internal static string GetKey(int index)
        {
            return Themes[index].Key;
        }

        // Returns the localized names of the available themes.
        internal static string[] GetNames()
        {
            return Array.ConvertAll(Themes, theme => L10n.Get(theme.Name));
        }

        // Selects the theme identified by the given key.
        internal static void Select(string key)
        {
            selected = Themes[GetIndex(key)];
        }

        // Applies the current theme to a dialog and its controls.
        internal static void StyleDialog(Form form)
        {
            form.ShowIcon = false;
            form.Load += delegate { ApplyTo(form); };
            form.SystemColorsChanged += delegate { ApplyTo(form); };
        }

        // Applies the form colors and repaints child controls for the active theme.
        internal static void ApplyTo(Form form)
        {
            ThemeStyle theme = Current;
            form.BackColor = theme == null ? SystemColors.Control : theme.Surface;
            form.ForeColor = theme == null ? SystemColors.ControlText : theme.Ink;
            form.Invalidate(true);
        }

        // Draws the vertical gradient, one-pixel border and highlight for the given Office button state.
        internal void PaintButton(Graphics graphics, Rectangle bounds, ThemeButtonState state)
        {
            Color start = Light;
            Color end = Shade;
            Color border = Border;
            switch (state)
            {
                case ThemeButtonState.Disabled:
                    start = Surface;
                    end = disabledButtonFace;
                    border = disabledButtonBorder;
                    break;
                case ThemeButtonState.Pressed:
                    start = FromRgb(0xF9A64E);
                    end = FromRgb(0xFFD897);
                    border = ActiveButtonBorder;
                    break;
                case ThemeButtonState.Hovered:
                    start = FromRgb(0xFFF6C5);
                    end = FromRgb(0xFFCE76);
                    border = ActiveButtonBorder;
                    break;
                case ThemeButtonState.Selected:
                    start = FromRgb(0xFFDBA2);
                    end = FromRgb(0xFFB968);
                    border = ActiveButtonBorder;
                    break;
            }

            using (LinearGradientBrush brush = new LinearGradientBrush(bounds, start, end, LinearGradientMode.Vertical))
            using (Pen outline = new Pen(border))
            {
                if (state == ThemeButtonState.Normal)
                {
                    // The two nearby stops produce the gloss transition around the middle.
                    brush.InterpolationColors = new ColorBlend
                    {
                        Colors = new[] { start, ButtonFace, Blend(ButtonFace, end, 0.55F), end },
                        Positions = new[] { 0F, 0.48F, 0.52F, 1F }
                    };
                }
                graphics.FillRectangle(brush, bounds);
                graphics.DrawRectangle(outline, bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
            }

            if (state != ThemeButtonState.Disabled && bounds.Width > 3 && bounds.Height > 3)
            {
                using (Pen highlight = new Pen(Blend(start, Color.White, 0.65F)))
                {
                    graphics.DrawLine(highlight, bounds.Left + 1, bounds.Top + 1, bounds.Right - 2, bounds.Top + 1);
                    graphics.DrawLine(highlight, bounds.Left + 1, bounds.Top + 1, bounds.Left + 1, bounds.Bottom - 2);
                }
            }
        }

        // Paints a gradient using the native renderer when available.
        internal static void PaintGradient(Graphics graphics, Rectangle bounds, Color start, Color end)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }

            if (!Win32xxTheme.TryPaint(graphics, bounds, start, end))
            {
                using (LinearGradientBrush brush = new LinearGradientBrush(bounds, start, end, LinearGradientMode.Vertical))
                {
                    graphics.FillRectangle(brush, bounds);
                }
            }
        }

        // Draws the themed row selection background and border.
        internal static void PaintSelection(Graphics graphics, Rectangle bounds)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }

            using (SolidBrush brush = new SolidBrush(Selection))
            using (Pen pen = new Pen(SelectionBorder))
            {
                graphics.FillRectangle(brush, bounds);
                graphics.DrawRectangle(pen, bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);
            }
        }

        // Draws the themed header background.
        internal static void PaintHeader(Graphics graphics, Rectangle bounds, ThemeStyle theme)
        {
            using (SolidBrush brush = new SolidBrush(theme.Surface))
            {
                graphics.FillRectangle(brush, bounds);
            }
            PaintBottomBorder(graphics, bounds, theme.Border);
        }

        // Paints a border along the bottom edge of the bounds.
        internal static void PaintBottomBorder(Graphics graphics, Rectangle bounds, Color border)
        {
            using (Pen pen = new Pen(border))
            {
                graphics.DrawLine(pen, bounds.Left, bounds.Bottom - 1, bounds.Right - 1, bounds.Bottom - 1);
            }
        }

        // Draws a row focus indicator using colors appropriate to its selection.
        internal static void DrawRowFocus(DrawItemEventArgs e, bool themedSelection, Color textColor)
        {
            if (!themedSelection)
            {
                e.DrawFocusRectangle();
            }
            else if ((e.State & (DrawItemState.Focus | DrawItemState.NoFocusRect)) == DrawItemState.Focus)
            {
                Rectangle bounds = Rectangle.Inflate(e.Bounds, -2, -2);
                ControlPaint.DrawFocusRectangle(e.Graphics, bounds, textColor, Selection);
            }
        }

        // Converts a packed RGB value to a drawing color.
        private static Color FromRgb(int rgb)
        {
            return Color.FromArgb(unchecked((int)0xff000000) | rgb);
        }

        // Interpolates the RGB channels from start (0) to end (1).
        private static Color Blend(Color start, Color end, float amount)
        {
            return Color.FromArgb(
                start.R + (int)((end.R - start.R) * amount),
                start.G + (int)((end.G - start.G) * amount),
                start.B + (int)((end.B - start.B) * amount));
        }
    }

    internal sealed class ThemeFrame : Panel
    {
        internal const int BorderWidth = 1;
        private readonly Control content;
        private Size borderSize;

        // Wraps content in a panel that draws the themed frame.
        public ThemeFrame(Control content)
        {
            this.content = content;
            Bounds = content.Bounds;
            Padding = new Padding(BorderWidth);
            SetStyle(ControlStyles.AllPaintingInWmPaint, true);
            content.Dock = DockStyle.Fill;
            Controls.Add(content);
        }

        // Updates the wrapped content and repaints the frame after resizing.
        protected override void OnSizeChanged(EventArgs e)
        {
            Size previous = borderSize;
            Size current = ClientSize;
            borderSize = current;
            base.OnSizeChanged(e);

            if (current.Width != previous.Width)
            {
                Invalidate(new Rectangle(previous.Width - BorderWidth, 0, BorderWidth, current.Height));
                Invalidate(new Rectangle(current.Width - BorderWidth, 0, BorderWidth, current.Height));
            }
            if (current.Height != previous.Height)
            {
                Invalidate(new Rectangle(0, previous.Height - BorderWidth, current.Width, BorderWidth));
                Invalidate(new Rectangle(0, current.Height - BorderWidth, current.Width, BorderWidth));
            }
        }

        // Paints the frame background and border.
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (!content.Visible)
            {
                base.OnPaintBackground(e);
            }
            ThemeStyle theme = ThemeStyle.Current;
            Color border = theme == null ? SystemColors.WindowFrame : theme.Border;
            ControlPaint.DrawBorder(e.Graphics, ClientRectangle, border, ButtonBorderStyle.Solid);
        }
    }

    internal sealed class ThemeHeader : Panel
    {
        // Creates a panel for drawing a themed section header.
        public ThemeHeader()
        {
            DoubleBuffered = true;
        }

        // Paints the header using the active theme or the default background.
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            ThemeStyle theme = ThemeStyle.Current;
            if (theme == null)
            {
                base.OnPaintBackground(e);
                return;
            }

            ThemeStyle.PaintHeader(e.Graphics, ClientRectangle, theme);
        }
    }

    internal sealed class ThemeHeaderActions : FlowLayoutPanel
    {
        internal ThemeHeaderActions()
        {
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Dock = DockStyle.Right;
            Padding = new Padding(0, 2, 0, 0);
            WrapContents = false;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            ThemeStyle theme = ThemeStyle.Current;
            if (theme == null)
            {
                base.OnPaintBackground(e);
            }
            else
            {
                ThemeStyle.PaintHeader(e.Graphics, ClientRectangle, theme);
            }
        }
    }

    internal sealed class ThemeToolbarRenderer : ToolStripSystemRenderer, IDisposable
    {
        private ThemeStyle gradientTheme;
        private Bitmap gradientStrip;
        private TextureBrush gradientBrush;

        // Draws the toolbar background using the active theme when applicable.
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            ThemeStyle theme = ThemeStyle.Current;
            if (theme == null)
            {
                base.OnRenderToolStripBackground(e);
            }
            else if (e.ToolStrip.ClientSize.Width > 0 && e.ToolStrip.ClientSize.Height > 0)
            {
                Rectangle bounds = e.ToolStrip.ClientRectangle;
                if (gradientBrush == null || gradientTheme != theme || gradientStrip.Height != bounds.Height)
                {
                    Dispose();
                    gradientStrip = new Bitmap(1, bounds.Height, PixelFormat.Format24bppRgb);
                    using (Graphics graphics = Graphics.FromImage(gradientStrip))
                    {
                        ThemeStyle.PaintGradient(graphics, new Rectangle(0, 0, 1, bounds.Height), theme.Light, theme.Shade);
                    }
                    gradientBrush = new TextureBrush(gradientStrip, WrapMode.Tile);
                    gradientTheme = theme;
                }
                e.Graphics.FillRectangle(gradientBrush, Rectangle.Intersect(bounds, e.AffectedBounds));
            }
        }

        // Draws the themed toolbar border.
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            ThemeStyle theme = ThemeStyle.Current;
            if (theme == null)
            {
                base.OnRenderToolStripBorder(e);
                return;
            }

            ThemeStyle.PaintBottomBorder(e.Graphics, e.ToolStrip.ClientRectangle, theme.Border);
        }

        // Draws the background of an active toolbar button.
        protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
        {
            if (ThemeStyle.Current == null)
            {
                base.OnRenderButtonBackground(e);
                return;
            }

            PaintActiveItem(e);
        }

        // Draws the background of an active toolbar drop-down button.
        protected override void OnRenderDropDownButtonBackground(ToolStripItemRenderEventArgs e)
        {
            if (ThemeStyle.Current == null)
            {
                base.OnRenderDropDownButtonBackground(e);
                return;
            }

            PaintActiveItem(e);
        }

        // Sets the toolbar arrow color for the active theme.
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            ThemeStyle theme = ThemeStyle.Current;
            if (theme != null && e.Item.Enabled && e.Item is ToolStripDropDownButton)
            {
                e.ArrowColor = theme.Ink;
            }
            base.OnRenderArrow(e);
        }

        // Paints the selection background for an active toolbar item.
        private static void PaintActiveItem(ToolStripItemRenderEventArgs e)
        {
            if (e.Item.Selected || e.Item.Pressed)
            {
                ThemeStyle.PaintSelection(e.Graphics, new Rectangle(Point.Empty, e.Item.Size));
            }
        }

        // Disposes the cached gradient brush and bitmap used by the toolbar renderer.
        public void Dispose()
        {
            if (gradientBrush != null)
            {
                gradientBrush.Dispose();
                gradientBrush = null;
            }
            if (gradientStrip != null)
            {
                gradientStrip.Dispose();
                gradientStrip = null;
            }
            gradientTheme = null;
        }
    }
}
