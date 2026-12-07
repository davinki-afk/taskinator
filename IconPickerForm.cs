using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Taskinator
{
    public class IconPickerForm : Form
    {
        private readonly IconGridControl iconsPanel;
        // Builds the icon picker and selects the current icon.
        public IconPickerForm(string selectedKey)
        {
            ThemeStyle.StyleDialog(this);
            Text = L10n.Get(TextId.IconPicker);
            Font = new Font("Tahoma", 8.25F);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(420, 360);
            Label prompt = new Label();
            prompt.AutoSize = true;
            prompt.Location = new Point(12, 12);
            prompt.Text = L10n.Get(TextId.ChooseListIcon);
            Controls.Add(prompt);

            iconsPanel = new IconGridControl(ListIconCatalog.GetOptions());
            iconsPanel.Location = new Point(12, 32);
            iconsPanel.Size = new Size(396, 270);
            iconsPanel.SelectedKey = selectedKey;
            iconsPanel.IconDoubleClick += IconGrid_DoubleClick;
            Controls.Add(new ThemeFrame(iconsPanel)
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            });

            Button okButton = new ThemeButton();
            okButton.DialogResult = DialogResult.OK;
            okButton.Location = new Point(252, 320);
            okButton.Size = new Size(75, 25);
            okButton.Text = L10n.Get(TextId.OK);
            okButton.Click += OkButton_Click;
            Controls.Add(okButton);

            Button cancelButton = new ThemeButton();
            cancelButton.DialogResult = DialogResult.Cancel;
            cancelButton.Location = new Point(333, 320);
            cancelButton.Size = new Size(75, 25);
            cancelButton.Text = L10n.Get(TextId.Cancel);
            Controls.Add(cancelButton);

            AcceptButton = okButton;
            CancelButton = cancelButton;
        }

        public string SelectedKey
        {
            get
            {
                return iconsPanel.SelectedKey;
            }
        }

        // Accepts the icon chosen by double-clicking the grid.
        private void IconGrid_DoubleClick(object sender, EventArgs e)
        {
            DialogResult = DialogResult.OK;
        }

        // Confirms the grid selection and closes the picker.
        private void OkButton_Click(object sender, EventArgs e)
        {
            if (String.IsNullOrEmpty(iconsPanel.SelectedKey))
            {
                MessageBox.Show(this, L10n.Get(TextId.IconRequired), "Taskinator", MessageBoxButtons.OK, MessageBoxIcon.Information);
                DialogResult = DialogResult.None;
            }
        }

        private class IconGridControl : Panel
        {
            private const int TileSize = 32;
            private const int Gap = 12;
            private const int PaddingSize = 8;
            private readonly IList<ListIconOption> options;
            private string selectedKey;

            // Initializes the scrollable grid with the available icons.
            public IconGridControl(IList<ListIconOption> options)
            {
                this.options = options;
                AutoScroll = true;
                BackColor = SystemColors.Window;
                DoubleBuffered = true;
                TabStop = true;
                Cursor = Cursors.Hand;
            }

            public event EventHandler IconDoubleClick;

            public string SelectedKey
            {
                get
                {
                    return String.IsNullOrEmpty(selectedKey) && options.Count > 0
                        ? options[0].Key
                        : selectedKey;
                }
                set
                {
                    selectedKey = value;
                    if (!ContainsKey(selectedKey) && options.Count > 0)
                    {
                        selectedKey = options[0].Key;
                    }
                    Invalidate();
                }
            }

            // Recalculates the grid's scrollable area after a resize.
            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e);
                UpdateScrollSize();
                Invalidate();
            }

            // Renders the visible icon cells and highlights the selected icon.
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                int columns = GetColumnCount();
                e.Graphics.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);

                for (int index = 0; index < options.Count; index++)
                {
                    int column = index % columns;
                    int row = index / columns;
                    Rectangle tile = new Rectangle(
                        PaddingSize + column * (TileSize + Gap),
                        PaddingSize + row * (TileSize + Gap),
                        TileSize,
                        TileSize);

                    if (options[index].Key == selectedKey)
                    {
                        using (Brush selectionBrush = new SolidBrush(SystemColors.Highlight))
                        {
                            e.Graphics.FillRectangle(selectionBrush, tile);
                        }
                    }

                    Image image = options[index].Image;
                    int imageX = tile.Left + (tile.Width - image.Width) / 2;
                    int imageY = tile.Top + (tile.Height - image.Height) / 2;
                    e.Graphics.DrawImageUnscaled(image, imageX, imageY);
                }
            }

            // Selects the icon under the mouse pointer.
            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                Focus();
                int index = GetIndexAt(e.Location);
                if (index >= 0)
                {
                    selectedKey = options[index].Key;
                    Invalidate();
                }
            }

            // Forwards the grid double-click to listeners.
            protected override void OnDoubleClick(EventArgs e)
            {
                base.OnDoubleClick(e);
                if (IconDoubleClick != null)
                {
                    IconDoubleClick(this, e);
                }
            }

            // Calculates how many icon cells fit across the client area.
            private int GetColumnCount()
            {
                int availableWidth = ClientSize.Width - PaddingSize * 2;
                return Math.Max(1, (availableWidth + Gap) / (TileSize + Gap));
            }

            // Finds the icon cell at a client point, accounting for scrolling.
            private int GetIndexAt(Point point)
            {
                Point contentPoint = new Point(
                    point.X - AutoScrollPosition.X,
                    point.Y - AutoScrollPosition.Y);
                int columns = GetColumnCount();
                int column = (contentPoint.X - PaddingSize) / (TileSize + Gap);
                int row = (contentPoint.Y - PaddingSize) / (TileSize + Gap);
                if (column < 0 || row < 0 || column >= columns)
                {
                    return -1;
                }

                int tileX = PaddingSize + column * (TileSize + Gap);
                int tileY = PaddingSize + row * (TileSize + Gap);
                if (contentPoint.X < tileX || contentPoint.Y < tileY ||
                    contentPoint.X >= tileX + TileSize || contentPoint.Y >= tileY + TileSize)
                {
                    return -1;
                }

                int index = row * columns + column;
                return index < options.Count ? index : -1;
            }

            // Checks whether the grid contains an icon with the given key.
            private bool ContainsKey(string key)
            {
                foreach (ListIconOption option in options)
                {
                    if (option.Key == key)
                    {
                        return true;
                    }
                }
                return false;
            }

            // Updates the scrollable extent to accommodate all icon rows.
            private void UpdateScrollSize()
            {
                int columns = GetColumnCount();
                int rows = (options.Count + columns - 1) / columns;
                AutoScrollMinSize = new Size(
                    PaddingSize * 2 + columns * TileSize + Math.Max(0, columns - 1) * Gap,
                    PaddingSize * 2 + rows * TileSize + Math.Max(0, rows - 1) * Gap);
            }
        }
    }
}
