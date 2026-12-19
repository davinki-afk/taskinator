using System.Drawing;
using System.Windows.Forms;

namespace Taskinator
{
    // Opens the choices when there is no available primary command for the active pane.
    internal sealed class ContextActionSplitButton : ToolStripSplitButton
    {
        protected override void OnButtonClick(System.EventArgs e)
        {
            if (DefaultItem == null)
            {
                ShowDropDown();
                return;
            }
            base.OnButtonClick(e);
        }
    }

    internal enum ActionGlyph
    {
        Plus,
        Pencil,
        Cross,
        Eraser
    }

    // Pairs a task or list action icon with the shared Office button renderer.
    internal sealed class ActionButton : ThemeButton
    {
        // Creates a compact action button with the icon for the requested glyph.
        public ActionButton(ActionGlyph glyph)
        {
            Size = new Size(32, 26);
            UseVisualStyleBackColor = true;
            ImageAlign = ContentAlignment.MiddleCenter;
            Image = GetGlyphImage(glyph);
        }

        internal static Image GetGlyphImage(ActionGlyph glyph)
        {
            switch (glyph)
            {
                case ActionGlyph.Plus:
                    return ListIconCatalog.GetImage("103.png");
                case ActionGlyph.Pencil:
                    return ListIconCatalog.GetImage("018.png");
                case ActionGlyph.Cross:
                    return ListIconCatalog.GetImage("101.png");
                case ActionGlyph.Eraser:
                    return ListIconCatalog.GetImage("eraser.png");
                default:
                    return null;
            }
        }
    }
}
