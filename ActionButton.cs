using System.Drawing;
using System.Windows.Forms;

namespace Taskinator
{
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

            switch (glyph)
            {
                case ActionGlyph.Plus:
                    Image = ListIconCatalog.GetImage("103.png");
                    break;
                case ActionGlyph.Pencil:
                    Image = ListIconCatalog.GetImage("018.png");
                    break;
                case ActionGlyph.Cross:
                    Image = ListIconCatalog.GetImage("101.png");
                    break;
                case ActionGlyph.Eraser:
                    Image = ListIconCatalog.GetImage("eraser.png");
                    break;
            }
        }
    }
}
