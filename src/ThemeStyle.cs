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
        internal static readonly Color ActiveButtonBorder = Color.FromArgb(23, 28, 121);
        internal static readonly Color HoverStart = FromRgb(0xFFF6C5);
        internal static readonly Color HoverEnd = FromRgb(0xFFCE76);
        internal static readonly Color PressedStart = FromRgb(0xF9A64E);
        internal static readonly Color PressedEnd = FromRgb(0xFFD897);
        internal static readonly Color CheckedStart = FromRgb(0xFFDBA2);
        internal static readonly Color CheckedEnd = FromRgb(0xFFB968);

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

        internal static ThemeStyle ToolbarPalette
        {
            get { return Current ?? Themes[DefaultIndex]; }
        }

        internal Color WorkspaceStart { get { return Blend(Surface, Shade, 0.65F); } }
        internal Color WorkspaceEnd { get { return Blend(Surface, Light, 0.15F); } }
        internal Color ToolbarLight { get { return Blend(Light, Surface, 0.2F); } }
        internal Color ToolbarMiddle { get { return Blend(Surface, Shade, 0.4F); } }
        internal Color ToolbarDark { get { return Blend(Shade, Border, 0.75F); } }

        // Aligns the lightening horizontal gradient across all exposed window surfaces.
        internal void PaintWorkspace(Graphics graphics, Control control, Rectangle bounds)
        {
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }
            Form form = control.FindForm();
            int width = form == null ? control.ClientSize.Width : form.ClientSize.Width;
            int offset = form == null ? 0 : form.PointToClient(control.PointToScreen(Point.Empty)).X;
            Rectangle gradientBounds = new Rectangle(-offset, 0, Math.Max(1, width), 1);
            using (var brush = new LinearGradientBrush(gradientBounds, WorkspaceStart, WorkspaceEnd,
                LinearGradientMode.Horizontal))
            {
                graphics.FillRectangle(brush, bounds);
            }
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
                    start = PressedStart;
                    end = PressedEnd;
                    border = ActiveButtonBorder;
                    break;
                case ThemeButtonState.Hovered:
                    start = HoverStart;
                    end = HoverEnd;
                    border = ActiveButtonBorder;
                    break;
                case ThemeButtonState.Selected:
                    start = CheckedStart;
                    end = CheckedEnd;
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
        internal static Color Blend(Color start, Color end, float amount)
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

    internal sealed class ThemeWorkspacePanel : Panel
    {
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            ThemeStyle theme = ThemeStyle.Current;
            if (theme == null)
            {
                base.OnPaintBackground(e);
                return;
            }
            theme.PaintWorkspace(e.Graphics, this, ClientRectangle);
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

            theme.PaintWorkspace(e.Graphics, this, ClientRectangle);
            ThemeStyle.PaintBottomBorder(e.Graphics, ClientRectangle, theme.Border);
        }
    }

    // Supplies the three Office-style palettes to the professional WinForms renderer.
    internal sealed class ThemeToolbarColors : ProfessionalColorTable
    {
        private static ThemeStyle Palette { get { return ThemeStyle.ToolbarPalette; } }

        internal ThemeToolbarColors()
        {
            UseSystemColors = false;
        }

        public override Color ToolStripGradientBegin { get { return Palette.ToolbarLight; } }
        public override Color ToolStripGradientMiddle { get { return Palette.ToolbarMiddle; } }
        public override Color ToolStripGradientEnd { get { return Palette.ToolbarDark; } }
        public override Color ToolStripPanelGradientBegin { get { return Palette.WorkspaceStart; } }
        public override Color ToolStripPanelGradientEnd { get { return Palette.WorkspaceEnd; } }
        public override Color RaftingContainerGradientBegin { get { return Palette.Light; } }
        public override Color RaftingContainerGradientEnd { get { return Palette.Shade; } }
        public override Color MenuStripGradientBegin { get { return Palette.WorkspaceStart; } }
        public override Color MenuStripGradientEnd { get { return Palette.WorkspaceEnd; } }
        public override Color ToolStripBorder { get { return Palette.Border; } }
        public override Color GripDark { get { return Palette.Border; } }
        public override Color GripLight { get { return Color.White; } }
        public override Color SeparatorDark { get { return Palette.Border; } }
        public override Color SeparatorLight { get { return Palette.Light; } }

        public override Color ToolStripDropDownBackground { get { return Color.FromArgb(250, 250, 250); } }
        public override Color MenuBorder { get { return ThemeStyle.Blend(Palette.Border, Palette.Ink, 0.35F); } }
        public override Color ImageMarginGradientBegin { get { return Palette.Surface; } }
        public override Color ImageMarginGradientMiddle { get { return Palette.Surface; } }
        public override Color ImageMarginGradientEnd { get { return Palette.Surface; } }
        public override Color ImageMarginRevealedGradientBegin { get { return Palette.Surface; } }
        public override Color ImageMarginRevealedGradientMiddle { get { return Palette.Surface; } }
        public override Color ImageMarginRevealedGradientEnd { get { return Palette.Surface; } }

        public override Color ButtonSelectedBorder { get { return ThemeStyle.ActiveButtonBorder; } }
        public override Color ButtonSelectedGradientBegin { get { return ThemeStyle.HoverStart; } }
        public override Color ButtonSelectedGradientMiddle { get { return ThemeStyle.Blend(ThemeStyle.HoverStart, ThemeStyle.HoverEnd, 0.45F); } }
        public override Color ButtonSelectedGradientEnd { get { return ThemeStyle.HoverEnd; } }
        public override Color ButtonSelectedHighlight { get { return ThemeStyle.HoverStart; } }
        public override Color ButtonSelectedHighlightBorder { get { return ThemeStyle.ActiveButtonBorder; } }
        public override Color ButtonPressedBorder { get { return ThemeStyle.ActiveButtonBorder; } }
        public override Color ButtonPressedGradientBegin { get { return ThemeStyle.PressedStart; } }
        public override Color ButtonPressedGradientMiddle { get { return ThemeStyle.Blend(ThemeStyle.PressedStart, ThemeStyle.PressedEnd, 0.5F); } }
        public override Color ButtonPressedGradientEnd { get { return ThemeStyle.PressedEnd; } }
        public override Color ButtonPressedHighlight { get { return ThemeStyle.PressedEnd; } }
        public override Color ButtonPressedHighlightBorder { get { return ThemeStyle.ActiveButtonBorder; } }
        public override Color ButtonCheckedGradientBegin { get { return ThemeStyle.CheckedStart; } }
        public override Color ButtonCheckedGradientMiddle { get { return ThemeStyle.Blend(ThemeStyle.CheckedStart, ThemeStyle.CheckedEnd, 0.5F); } }
        public override Color ButtonCheckedGradientEnd { get { return ThemeStyle.CheckedEnd; } }
        public override Color ButtonCheckedHighlight { get { return ThemeStyle.CheckedStart; } }
        public override Color ButtonCheckedHighlightBorder { get { return ThemeStyle.ActiveButtonBorder; } }
        public override Color CheckBackground { get { return ThemeStyle.CheckedStart; } }
        public override Color CheckSelectedBackground { get { return ThemeStyle.HoverEnd; } }
        public override Color CheckPressedBackground { get { return ThemeStyle.PressedStart; } }

        public override Color MenuItemSelected { get { return ThemeStyle.Selection; } }
        public override Color MenuItemBorder { get { return ThemeStyle.ActiveButtonBorder; } }
        public override Color MenuItemSelectedGradientBegin { get { return ThemeStyle.HoverStart; } }
        public override Color MenuItemSelectedGradientEnd { get { return ThemeStyle.HoverEnd; } }
        public override Color MenuItemPressedGradientBegin { get { return Palette.Light; } }
        public override Color MenuItemPressedGradientMiddle { get { return Palette.Surface; } }
        public override Color MenuItemPressedGradientEnd { get { return Palette.Shade; } }
        public override Color OverflowButtonGradientBegin { get { return Palette.Surface; } }
        public override Color OverflowButtonGradientMiddle { get { return Palette.Shade; } }
        public override Color OverflowButtonGradientEnd { get { return Palette.Border; } }
    }

    internal sealed class ThemeToolbarRenderer : ToolStripProfessionalRenderer, IDisposable
    {
        private ThemeStyle gradientTheme;
        private Bitmap gradientStrip;
        private TextureBrush gradientBrush;

        internal ThemeToolbarRenderer() : base(new ThemeToolbarColors())
        {
            RoundedEdges = true;
        }

        // Keeps the main toolbar gradient cached and uses Win32++ when available.
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            ThemeStyle theme = ThemeStyle.Current;
            if (theme == null)
            {
                base.OnRenderToolStripBackground(e);
                return;
            }
            if (e.ToolStrip is MenuStrip)
            {
                theme.PaintWorkspace(e.Graphics, e.ToolStrip, e.AffectedBounds);
                return;
            }
            if (e.ToolStrip is ToolStripDropDown)
            {
                using (var brush = new SolidBrush(ColorTable.ToolStripDropDownBackground))
                {
                    e.Graphics.FillRectangle(brush, e.AffectedBounds);
                }
                return;
            }

            Rectangle bounds = e.ToolStrip.ClientRectangle;
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                return;
            }

            bool vertical = e.ToolStrip.Orientation == Orientation.Vertical;
            Size size = vertical ? new Size(bounds.Width, 1) : new Size(1, bounds.Height);
            if (gradientBrush == null || gradientTheme != theme || gradientStrip.Size != size)
            {
                Dispose();
                gradientStrip = new Bitmap(size.Width, size.Height, PixelFormat.Format24bppRgb);
                Rectangle gradientBounds = new Rectangle(Point.Empty, size);
                using (Graphics graphics = Graphics.FromImage(gradientStrip))
                {
                    if (vertical)
                    {
                        using (var brush = new LinearGradientBrush(gradientBounds, theme.ToolbarLight, theme.ToolbarDark,
                            LinearGradientMode.Horizontal))
                        {
                            brush.InterpolationColors = new ColorBlend
                            {
                                Colors = new[] { theme.ToolbarLight, theme.ToolbarMiddle, theme.ToolbarDark },
                                Positions = new[] { 0F, 0.5F, 1F }
                            };
                            graphics.FillRectangle(brush, gradientBounds);
                        }
                    }
                    else
                    {
                        int middle = Math.Max(1, size.Height / 2);
                        ThemeStyle.PaintGradient(graphics, new Rectangle(0, 0, 1, middle), theme.ToolbarLight, theme.ToolbarMiddle);
                        ThemeStyle.PaintGradient(graphics, new Rectangle(0, middle, 1, size.Height - middle),
                            theme.ToolbarMiddle, theme.ToolbarDark);
                    }
                }
                gradientBrush = new TextureBrush(gradientStrip, WrapMode.Tile);
                gradientTheme = theme;
            }
            e.Graphics.FillRectangle(gradientBrush, Rectangle.Intersect(bounds, e.AffectedBounds));
        }

        protected override void OnRenderToolStripPanelBackground(ToolStripPanelRenderEventArgs e)
        {
            ThemeStyle theme = ThemeStyle.Current;
            if (theme == null)
            {
                base.OnRenderToolStripPanelBackground(e);
                return;
            }
            theme.PaintWorkspace(e.Graphics, e.ToolStripPanel, e.ToolStripPanel.ClientRectangle);
            e.Handled = true;
        }

        // Draws four evenly spaced embossed dots on the toolbar's move handle.
        protected override void OnRenderGrip(ToolStripGripRenderEventArgs e)
        {
            ThemeStyle theme = ThemeStyle.Current;
            if (theme == null)
            {
                base.OnRenderGrip(e);
                return;
            }

            // Grip graphics are already translated to the grip's local origin.
            Rectangle bounds = new Rectangle(Point.Empty, e.GripBounds.Size);
            bool vertical = e.GripDisplayStyle == ToolStripGripDisplayStyle.Vertical;
            int length = vertical ? bounds.Height : bounds.Width;
            int step = Math.Max(1, Math.Min(4, (length - 3) / 3));
            int start = Math.Max(0, (length - (3 * step + 3)) / 2);
            using (var dark = new SolidBrush(ThemeStyle.Blend(theme.Border, theme.Ink, 0.4F)))
            using (var light = new SolidBrush(Color.White))
            {
                for (int i = 0; i < 4; i++)
                {
                    int offset = start + i * step;
                    int x = vertical ? bounds.Left + (bounds.Width - 3) / 2 : bounds.Left + offset;
                    int y = vertical ? bounds.Top + offset : bounds.Top + (bounds.Height - 3) / 2;
                    e.Graphics.FillRectangle(light, x + 1, y + 1, 2, 2);
                    e.Graphics.FillRectangle(dark, x, y, 2, 2);
                }
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            ThemeStyle theme = ThemeStyle.Current;
            if (theme != null)
            {
                e.TextColor = e.Item.Enabled ? theme.Ink : theme.DisabledButtonInk;
            }
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            ThemeStyle theme = ThemeStyle.Current;
            if (theme != null)
            {
                e.ArrowColor = e.Item.Enabled ? theme.Ink : theme.DisabledButtonInk;
            }
            base.OnRenderArrow(e);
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
