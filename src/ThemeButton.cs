using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace Taskinator
{
    // The five Office surfaces used by dialog and action buttons.
    internal enum ThemeButtonState
    {
        Normal,
        Selected,
        Hovered,
        Pressed,
        Disabled
    }

    // Uses WinForms button behavior with custom painting for the Office themes.
    internal class ThemeButton : Button
    {
        // Keep one bitmap per state for this button's current theme and size.
        private readonly Bitmap[] surfaces = new Bitmap[(int)ThemeButtonState.Disabled + 1];
        private ThemeStyle surfaceTheme;
        private Size surfaceSize;
        private Image disabledIcon;
        private bool mouseOver;
        private bool mouseDown;
        private bool spaceDown;
        private bool isDefault;

        // Tracks the default dialog button so it can use the selected surface.
        public override void NotifyDefault(bool value)
        {
            base.NotifyDefault(value);
            isDefault = value;
            Invalidate();
        }

        // The Office surface covers the entire client area during OnPaint.
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (ThemeStyle.Current == null)
            {
                base.OnPaintBackground(e);
            }
        }

        // Draws the cached surface, then paints the live text, enabled icon and keyboard focus cue.
        protected override void OnPaint(PaintEventArgs e)
        {
            ThemeStyle theme = ThemeStyle.Current;
            if (theme == null)
            {
                if (surfaceTheme != null)
                {
                    ClearSurfaces();
                }
                base.OnPaint(e);
                return;
            }

            Rectangle bounds = ClientRectangle;
            if (bounds.Width < 2 || bounds.Height < 2)
            {
                return;
            }

            ThemeButtonState state = GetButtonState();
            Image image = Image;
            Bitmap surface = GetSurface(theme, bounds.Size, state, image);
            // Copy at the control's pixel size regardless of the bitmap's DPI metadata.
            e.Graphics.DrawImage(surface, bounds, 0, 0, surface.Width, surface.Height, GraphicsUnit.Pixel);
            Color ink = Enabled ? theme.Ink : theme.DisabledButtonInk;

            if (Enabled && image != null)
            {
                Point icon = new Point((bounds.Width - image.Width) / 2, (bounds.Height - image.Height) / 2);
                e.Graphics.DrawImageUnscaled(image, icon);
            }

            if (Text.Length > 0)
            {
                TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.PreserveGraphicsClipping;
                if (!UseMnemonic)
                {
                    flags |= TextFormatFlags.NoPrefix;
                }
                else if (!ShowKeyboardCues)
                {
                    flags |= TextFormatFlags.HidePrefix;
                }
                TextRenderer.DrawText(e.Graphics, Text, ThemeStyle.OfficeButtonFont, Rectangle.Inflate(bounds, -3, 0), ink, flags);
            }

            if (Enabled && Focused && ShowFocusCues && bounds.Width > 6 && bounds.Height > 6)
            {
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(bounds, -3, -3), ink, theme.Surface);
            }
        }

        // Resolves overlapping input states to the surface that takes precedence.
        private ThemeButtonState GetButtonState()
        {
            if (!Enabled)
            {
                return ThemeButtonState.Disabled;
            }
            if (spaceDown || (mouseDown && mouseOver))
            {
                return ThemeButtonState.Pressed;
            }
            if (mouseOver)
            {
                return ThemeButtonState.Hovered;
            }
            return Focused || isDefault ? ThemeButtonState.Selected : ThemeButtonState.Normal;
        }

        // Renders each state on demand and rebuilds the cache when the theme or size changes.
        private Bitmap GetSurface(ThemeStyle theme, Size size, ThemeButtonState state, Image icon)
        {
            if (surfaceTheme != theme || surfaceSize != size)
            {
                ClearSurfaces();
                surfaceTheme = theme;
                surfaceSize = size;
            }

            int index = (int)state;
            // Only the disabled surface includes the icon, so replacement affects that entry alone.
            if (state == ThemeButtonState.Disabled && disabledIcon != icon)
            {
                DisposeSurface(index);
                disabledIcon = icon;
            }

            Bitmap surface = surfaces[index];
            if (surface == null)
            {
                surface = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
                try
                {
                    using (Graphics canvas = Graphics.FromImage(surface))
                    {
                        theme.PaintButton(canvas, new Rectangle(Point.Empty, size), state);
                        if (state == ThemeButtonState.Disabled && icon != null)
                        {
                            ControlPaint.DrawImageDisabled(canvas, icon,
                                (size.Width - icon.Width) / 2, (size.Height - icon.Height) / 2, theme.Surface);
                        }
                    }
                    surfaces[index] = surface;
                }
                catch
                {
                    surface.Dispose();
                    throw;
                }
            }
            return surface;
        }

        // Releases a bitmap owned by the button and frees its cache slot.
        private void DisposeSurface(int index)
        {
            if (surfaces[index] != null)
            {
                surfaces[index].Dispose();
                surfaces[index] = null;
            }
        }

        // Releases the cached bitmaps and forgets the theme and icon used to render them.
        private void ClearSurfaces()
        {
            for (int i = 0; i < surfaces.Length; i++)
            {
                DisposeSurface(i);
            }
            surfaceTheme = null;
            disabledIcon = null;
        }

        // Releases the cached GDI+ bitmaps when the control is disposed.
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ClearSurfaces();
            }
            base.Dispose(disposing);
        }

        // Applies the hover state when the pointer enters the button.
        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            SetMouseOver(true);
        }

        // Clears hover when the pointer leaves the button.
        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            SetMouseOver(false);
        }

        // Rechecks the pointer position while a mouse press can capture motion outside the button.
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            SetMouseOver(ClientRectangle.Contains(e.Location));
        }

        // Starts the pressed appearance on a left-button press.
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                mouseDown = true;
                Invalidate();
            }
        }

        // Restores the appearance for the release position before WinForms processes the click.
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                mouseDown = false;
                SetMouseOver(ClientRectangle.Contains(e.Location));
                Invalidate();
            }
            base.OnMouseUp(e);
        }

        // Clears a pending mouse press when the button loses capture.
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            mouseDown = false;
            Invalidate();
        }

        // Shows the keyboard press on the first Space key-down event.
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyData == Keys.Space && !spaceDown)
            {
                spaceDown = true;
                Invalidate();
            }
        }

        // Clears the keyboard press before WinForms handles Space activation.
        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space)
            {
                spaceDown = false;
                Invalidate();
            }
            base.OnKeyUp(e);
        }

        // Cancels the keyboard press when focus moves to another control.
        protected override void OnLostFocus(EventArgs e)
        {
            spaceDown = false;
            base.OnLostFocus(e);
            Invalidate();
        }

        // Resets transient input states when the button is enabled or disabled.
        protected override void OnEnabledChanged(EventArgs e)
        {
            mouseOver = mouseDown = spaceDown = false;
            base.OnEnabledChanged(e);
        }

        // Requests a repaint only when the tracked hover state changes.
        private void SetMouseOver(bool value)
        {
            if (mouseOver != value)
            {
                mouseOver = value;
                Invalidate();
            }
        }
    }
}
