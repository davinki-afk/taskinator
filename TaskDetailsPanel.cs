using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Taskinator
{
    internal sealed class TaskDetailsPanel : Panel
    {
        private const int CharPositionMessage = 0x00D6; // EM_POSFROMCHAR
        private const int SetParagraphFormatMessage = 0x0400 + 71; // EM_SETPARAFORMAT
        private const int SpaceAfterMask = 0x00000080; // PFM_SPACEAFTER
        private const int DetailSpacingTwips = 60; // Four pixels at 96 DPI.
        // Keep the square and the first word of the tag together when a row wraps.
        private const string TagSwatchSpace = "\u00A0\u00A0\u00A0\u00A0\u00A0";
        private static readonly Padding BodyPadding = new Padding(8, 8, 8, 6);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr window, int message, ref Point position, IntPtr index);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr unused, ref ParagraphFormat format);

        // PARAFORMAT2 fields for the spacing mask. The remaining fields stay zero.
        [StructLayout(LayoutKind.Explicit, Size = 188)]
        private struct ParagraphFormat
        {
            [FieldOffset(0)] internal int Size;
            [FieldOffset(4)] internal int Mask;
            [FieldOffset(160)] internal int SpaceAfter;
        }

        private readonly Label heading;
        private readonly DetailsTextBox details;
        private readonly Panel detailsHost;
        private readonly Panel body;
        private readonly Panel iconColumn;
        private readonly List<KeyValuePair<int, Image>> detailIcons = new List<KeyValuePair<int, Image>>();
        private readonly ActionButton closeButton;
        private readonly ActionButton editButton;
        private readonly ThemeButton saveButton;
        private readonly ThemeButton cancelButton;
        private readonly TableLayoutPanel buttons;
        private readonly TableLayoutPanel editor;
        private readonly ToolTip actionToolTip;
        private readonly Label titleLabel;
        private readonly Label descriptionLabel;
        private readonly TextBox titleTextBox;
        private readonly TextBox descriptionTextBox;
        private readonly Font titleFont;
        private readonly Font labelFont;
        private TodoItem selectedTask;
        private TodoSubtask selectedSubtask;
        private IEnumerable<TodoTag> availableTags;
        private TaskEditorForm taskEditor;

        internal event EventHandler CloseRequested;
        internal event Action<TodoItem, TaskEditorForm> SaveTaskRequested;
        internal event Func<TodoSubtask, string, string, bool> SaveSubtaskRequested;
        internal TodoItem EditingTask { get; private set; }
        internal TodoSubtask EditingSubtask { get; private set; }
        internal bool EditorHasFocus { get { return editor.ContainsFocus || (taskEditor != null && taskEditor.ContainsFocus); } }

        internal TaskDetailsPanel(Label heading, Font font, int headerHeight, int actionsHeight, ToolTip actionToolTip)
        {
            this.heading = heading;
            this.actionToolTip = actionToolTip;
            titleFont = new Font(font.FontFamily, 10F, FontStyle.Bold);
            labelFont = new Font(font, FontStyle.Bold);

            var header = new ThemeHeader { Dock = DockStyle.Top, Height = headerHeight };
            var headerActions = new ThemeHeaderActions();
            editButton = new ActionButton(ActionGlyph.Pencil) { Enabled = false };
            editButton.Click += delegate { BeginEdit(); };
            closeButton = new ActionButton(ActionGlyph.Cross) { Margin = new Padding(3, 3, 0, 3) };
            closeButton.Click += delegate
            {
                if (CloseRequested != null)
                {
                    CloseRequested(this, EventArgs.Empty);
                }
            };
            headerActions.Controls.Add(editButton);
            headerActions.Controls.Add(closeButton);
            header.Controls.Add(heading);
            header.Controls.Add(headerActions);
            details = new DetailsTextBox
            {
                BackColor = SystemColors.Window,
                ForeColor = SystemColors.WindowText,
                BorderStyle = BorderStyle.None,
                DetectUrls = false,
                Dock = DockStyle.Fill,
                Font = font,
                ReadOnly = true,
                ScrollBars = RichTextBoxScrollBars.Vertical
            };
            iconColumn = new Panel { Dock = DockStyle.Left, Width = 22 };
            iconColumn.Paint += PaintDetailIcons;
            details.VScroll += delegate { iconColumn.Invalidate(); };
            details.ContentsResized += delegate { iconColumn.Invalidate(); };
            details.SizeChanged += delegate { iconColumn.Invalidate(); };
            details.SelectionChanged += delegate { iconColumn.Invalidate(); };
            detailsHost = new Panel { Dock = DockStyle.Fill };
            detailsHost.Controls.Add(details);
            detailsHost.Controls.Add(iconColumn);

            body = new Panel
            {
                BackColor = SystemColors.Window,
                ForeColor = SystemColors.WindowText,
                Padding = BodyPadding
            };

            titleLabel = new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 3) };
            titleTextBox = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 10) };
            descriptionLabel = new Label { AutoSize = true, Margin = new Padding(0, 0, 0, 3) };
            descriptionTextBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                AcceptsReturn = true,
                ScrollBars = ScrollBars.Vertical,
                Margin = Padding.Empty
            };
            saveButton = new ThemeButton { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 4, 0), Visible = false };
            cancelButton = new ThemeButton { Dock = DockStyle.Fill, Margin = new Padding(4, 0, 0, 0), Visible = false };
            saveButton.Click += delegate { SaveEdit(); };
            cancelButton.Click += delegate { EndEdit(); };
            buttons = new TableLayoutPanel
            {
                ColumnCount = 2,
                RowCount = 1,
                Dock = DockStyle.Bottom,
                Height = actionsHeight,
                Padding = new Padding(0, 5, 0, 0)
            };
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
            buttons.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            buttons.Controls.Add(saveButton, 0, 0);
            buttons.Controls.Add(cancelButton, 1, 0);

            editor = new TableLayoutPanel { ColumnCount = 1, RowCount = 4, Dock = DockStyle.Fill, Visible = false };
            editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            editor.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            editor.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            editor.Controls.Add(titleLabel, 0, 0);
            editor.Controls.Add(titleTextBox, 0, 1);
            editor.Controls.Add(descriptionLabel, 0, 2);
            editor.Controls.Add(descriptionTextBox, 0, 3);
            body.Controls.Add(detailsHost);
            body.Controls.Add(editor);
            Controls.Add(new ThemeFrame(body) { Dock = DockStyle.Fill });
            Controls.Add(buttons);
            Controls.Add(header);
        }

        internal void ApplyLanguage()
        {
            heading.Text = L10n.Get(TextId.TaskDetails);
            details.AccessibleName = heading.Text;
            closeButton.AccessibleName = L10n.Get(TextId.CloseTaskDetails);
            actionToolTip.SetToolTip(closeButton, closeButton.AccessibleName);
            titleLabel.Text = L10n.Get(TextId.Name);
            titleTextBox.AccessibleName = titleLabel.Text;
            descriptionLabel.Text = L10n.Get(TextId.Description);
            descriptionTextBox.AccessibleName = descriptionLabel.Text;
            saveButton.Text = L10n.Get(TextId.SaveTaskDetails);
            cancelButton.Text = L10n.Get(TextId.Cancel);
            SetEditCaption();
        }

        internal void ShowSelection(TodoItem task, TodoList list, TodoSubtask subtask, IEnumerable<TodoTag> tags, int selectedCount)
        {
            selectedTask = task;
            selectedSubtask = subtask;
            availableTags = tags;
            editButton.Enabled = task != null && EditingTask == null;
            SetEditCaption();
            detailIcons.Clear();
            details.ClearTagSwatches();
            details.Clear();
            if (task == null)
            {
                Write(selectedCount > 1
                    ? L10n.Format(TextId.TaskDetailsMultiple, selectedCount)
                    : L10n.Get(TextId.TaskDetailsEmpty), details.Font);
            }
            else
            {
                Write((subtask == null ? task.Title : subtask.Title) + "\n\n", titleFont);
                WriteField(TextId.TaskDetailsList, list == null ? null : list.Name,
                    list == null ? ListIconCatalog.DefaultIconKey : list.IconKey ?? ListIconCatalog.DefaultIconKey);
                if (subtask != null)
                {
                    WriteField(TextId.Task, task.Title);
                }
                bool complete = subtask == null ? task.IsComplete : subtask.IsComplete;
                WriteField(TextId.TaskDetailsStatus, L10n.Get(complete ? TextId.TaskDetailsComplete : TextId.TaskDetailsIncomplete),
                    complete ? "152.png" : "151.png");

                if (subtask == null)
                {
                    WriteTags(tags.Where(tag => task.TagIds.Contains(tag.Id)).ToArray());
                    WriteField(TextId.Reminder, task.ReminderUtc.HasValue
                        ? ReminderSchedule.FormatLocalTime(task.ReminderUtc.Value) : null, "052.png");
                    if (task.ReminderUtc.HasValue && task.ReminderAdvanceMinutes > 0)
                    {
                        WriteField(TextId.AdvanceReminder, ReminderSchedule.FormatAdvance(task.ReminderAdvanceMinutes), "052.png");
                    }
                }

                string description = subtask == null ? task.Description : subtask.Description;
                Write("\n", details.Font);
                AddDetailIcon("169.png");
                Write(L10n.Get(TextId.Description) + "\n", labelFont);
                Write(ValueOrDash(description), details.Font);

                if (subtask == null && task.Subtasks.Count > 0)
                {
                    int completed = task.Subtasks.Count(child => child.IsComplete);
                    Write("\n\n", details.Font);
                    AddDetailIcon("113.png");
                    Write(L10n.Format(TextId.SubtaskProgress, completed, task.Subtasks.Count), labelFont);
                    foreach (TodoSubtask child in task.Subtasks)
                    {
                        Write("\n• " + child.Title, details.Font);
                    }
                }
                ApplyDetailSpacing();
            }
            details.Select(0, 0);
            details.ScrollToCaret();
            details.Invalidate();
            iconColumn.Invalidate();
        }

        private void ApplyDetailSpacing()
        {
            var format = new ParagraphFormat
            {
                Size = Marshal.SizeOf(typeof(ParagraphFormat)),
                Mask = SpaceAfterMask,
                SpaceAfter = DetailSpacingTwips
            };
            details.SelectAll();
            SendMessage(details.Handle, SetParagraphFormatMessage, IntPtr.Zero, ref format);
        }

        private void SetEditCaption()
        {
            string caption = L10n.Get(selectedSubtask == null ? TextId.EditTask : TextId.EditSubtask);
            editButton.AccessibleName = caption;
            if (actionToolTip.GetToolTip(editButton) != caption)
            {
                actionToolTip.SetToolTip(editButton, caption);
            }
        }

        private void BeginEdit()
        {
            if (selectedTask == null)
            {
                return;
            }
            EditingTask = selectedTask;
            EditingSubtask = selectedSubtask;
            detailsHost.Hide();
            editButton.Enabled = false;
            saveButton.Show();
            cancelButton.Show();
            if (EditingSubtask == null)
            {
                taskEditor = new TaskEditorForm(EditingTask, availableTags, true) { Dock = DockStyle.Fill };
                body.Padding = Padding.Empty;
                body.Controls.Add(taskEditor);
                taskEditor.Show();
                taskEditor.FocusTitle();
            }
            else
            {
                titleTextBox.Text = EditingSubtask.Title;
                descriptionTextBox.Text = EditingSubtask.Description;
                editor.Show();
                titleTextBox.Focus();
            }
        }

        private void SaveEdit()
        {
            if (taskEditor != null)
            {
                if (SaveTaskRequested != null && taskEditor.TryAccept())
                {
                    SaveTaskRequested(EditingTask, taskEditor);
                }
                return;
            }

            string title = titleTextBox.Text.Trim();
            if (title.Length == 0)
            {
                MessageBox.Show(this, L10n.Get(TextId.NameRequired),
                    Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                titleTextBox.Focus();
                return;
            }
            if (SaveSubtaskRequested != null && SaveSubtaskRequested(EditingSubtask, title, descriptionTextBox.Text))
            {
                EndEdit();
            }
        }

        internal void EndEdit()
        {
            bool restoreFocus = EditorHasFocus || buttons.ContainsFocus;
            EditingTask = null;
            EditingSubtask = null;
            if (taskEditor != null)
            {
                taskEditor.Dispose();
                taskEditor = null;
                body.Padding = BodyPadding;
            }
            editor.Hide();
            saveButton.Hide();
            cancelButton.Hide();
            detailsHost.Show();
            editButton.Enabled = selectedTask != null;
            if (restoreFocus && editButton.CanFocus)
            {
                editButton.Focus();
            }
        }

        private void WriteField(TextId label, string value, string iconKey = null)
        {
            if (iconKey != null)
            {
                AddDetailIcon(iconKey);
            }
            Write(L10n.Get(label) + ": ", labelFont);
            Write(ValueOrDash(value) + "\n", details.Font);
        }

        private void WriteTags(TodoTag[] tags)
        {
            if (tags.Length == 0)
            {
                WriteField(TextId.Tags, null, "013.png");
                return;
            }

            AddDetailIcon("013.png");
            Write(L10n.Get(TextId.Tags) + ": ", labelFont);
            for (int i = 0; i < tags.Length; i++)
            {
                if (i > 0)
                {
                    Write(", ", details.Font);
                }

                TodoTag tag = tags[i];
                Color color = TagPalette.Colors[TagPalette.ValidIndex(tag.ColorIndex)];
                details.MarkTagSwatch(tag.ColorIndex);
                Write(TagSwatchSpace, details.Font);

                if (!SystemInformation.HighContrast)
                {
                    Color background = TagPalette.GetTextBackground(color, details.BackColor, true);
                    details.SelectionColor = color;
                    details.SelectionBackColor = background.IsEmpty ? details.BackColor : background;
                }
                Write(tag.ToString(), details.Font);
                details.SelectionColor = details.ForeColor;
                details.SelectionBackColor = details.BackColor;
            }
            Write("\n", details.Font);
        }

        private void AddDetailIcon(string iconKey)
        {
            detailIcons.Add(new KeyValuePair<int, Image>(details.SelectionStart, ListIconCatalog.GetImage(iconKey)));
        }

        private void PaintDetailIcons(object sender, PaintEventArgs e)
        {
            if (!details.IsHandleCreated)
            {
                return;
            }
            int lineHeight = details.Font.Height;
            int size = Math.Min(16, lineHeight);
            foreach (KeyValuePair<int, Image> icon in detailIcons)
            {
                int top = GetDetailLineTop(icon.Key) + (lineHeight - size) / 2;
                Rectangle bounds = new Rectangle(0, top, size, size);
                if (e.ClipRectangle.IntersectsWith(bounds))
                {
                    e.Graphics.DrawImage(icon.Value, bounds);
                }
            }
        }

        private int GetDetailLineTop(int characterIndex)
        {
            return details.GetCharacterPosition(characterIndex).Y;
        }

        private static string ValueOrDash(string value)
        {
            return String.IsNullOrWhiteSpace(value) ? "—" : value;
        }

        private void Write(string text, Font font)
        {
            details.SelectionFont = font;
            details.SelectedText = text;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
            {
                titleFont.Dispose();
                labelFont.Dispose();
            }
        }

        private sealed class DetailsTextBox : RichTextBox
        {
            private const int PaintMessage = 0x000F;
            private const int PrintMessage = 0x0317;
            private const int PrintClientMessage = 0x0318;
            private const int PrintClient = 0x0004;
            private readonly List<KeyValuePair<int, int>> tagSwatches = new List<KeyValuePair<int, int>>();

            internal void ClearTagSwatches()
            {
                tagSwatches.Clear();
            }

            internal void MarkTagSwatch(int colorIndex)
            {
                tagSwatches.Add(new KeyValuePair<int, int>(SelectionStart, colorIndex));
            }

            internal Point GetCharacterPosition(int characterIndex)
            {
                // RichEdit returns client coordinates after wrapping and scrolling.
                Point position = Point.Empty;
                SendMessage(Handle, CharPositionMessage, ref position, new IntPtr(characterIndex));
                return position;
            }

            protected override void OnVScroll(EventArgs e)
            {
                base.OnVScroll(e);
                if (tagSwatches.Count != 0)
                {
                    Invalidate();
                }
            }

            protected override void WndProc(ref Message message)
            {
                base.WndProc(ref message);
                if (tagSwatches.Count == 0)
                {
                    return;
                }
                if (message.Msg == PaintMessage && message.WParam == IntPtr.Zero)
                {
                    using (Graphics graphics = CreateGraphics())
                    {
                        PaintTagSwatches(graphics);
                    }
                }
                else if (message.WParam != IntPtr.Zero && (message.Msg == PaintMessage ||
                    message.Msg == PrintClientMessage ||
                    (message.Msg == PrintMessage && (message.LParam.ToInt64() & PrintClient) != 0)))
                {
                    using (Graphics graphics = Graphics.FromHdc(message.WParam))
                    {
                        PaintTagSwatches(graphics);
                    }
                }
            }

            private void PaintTagSwatches(Graphics graphics)
            {
                Rectangle viewport = ClientRectangle;
                graphics.SetClip(viewport, System.Drawing.Drawing2D.CombineMode.Intersect);
                foreach (KeyValuePair<int, int> swatch in tagSwatches)
                {
                    var bounds = new Rectangle(GetCharacterPosition(swatch.Key), new Size(TagPalette.TextInset, Font.Height));
                    if (viewport.IntersectsWith(bounds))
                    {
                        TagPalette.DrawSwatch(graphics, bounds, swatch.Value);
                    }
                }
            }
        }
    }
}
