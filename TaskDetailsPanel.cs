using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Taskinator
{
    internal sealed class TaskDetailsPanel : Panel
    {
        private const int CharPositionMessage = 0x00D6; // EM_POSFROMCHAR
        private const int SetRedrawMessage = 0x000B; // WM_SETREDRAW
        private const int SetParagraphFormatMessage = 0x0400 + 71; // EM_SETPARAFORMAT
        private const int SpaceAfterMask = 0x00000080; // PFM_SPACEAFTER
        private const int DetailSpacingTwips = 60; // Four pixels at 96 DPI.
        // Keep the square and the first word of the tag together when a row wraps.
        private const string TagSwatchSpace = "\u00A0\u00A0\u00A0\u00A0\u00A0";
        private static readonly Padding BodyPadding = new Padding(8, 8, 8, 6);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr window, int message, ref Point position, IntPtr index);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr value, IntPtr unused);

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

        private struct TextStyle
        {
            internal int Start;
            internal int Length;
            internal Font Font;
            internal Color Foreground;
            internal Color Background;
        }

        private readonly Label heading;
        private readonly DetailsTextBox details;
        private readonly Panel detailsHost;
        private readonly Panel body;
        private readonly Panel iconColumn;
        private readonly List<KeyValuePair<int, Image>> detailIcons = new List<KeyValuePair<int, Image>>();
        private readonly StringBuilder previewText = new StringBuilder();
        private readonly List<TextStyle> previewStyles = new List<TextStyle>();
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
        private TodoList selectedList;
        private TodoSubtask selectedSubtask;
        private int selectedCount;
        private IEnumerable<TodoTag> availableTags;
        private TaskEditorForm taskEditor;
        private bool previewDirty;
        private bool refreshQueued;
        private bool renderingPreview;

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
            iconColumn = new DetailsIconColumn { Dock = DockStyle.Left, Width = 22 };
            iconColumn.Paint += PaintDetailIcons;
            details.ViewportScrolled += RefreshScrolledDetails;
            details.ContentsResized += InvalidateDetailIcons;
            details.SizeChanged += InvalidateDetailIcons;
            details.SelectionChanged += InvalidateDetailIcons;
            detailsHost = new Panel { Dock = DockStyle.Fill };
            detailsHost.Controls.Add(details);
            detailsHost.Controls.Add(iconColumn);
            detailsHost.HandleCreated += delegate { QueuePreviewRefresh(); };
            detailsHost.VisibleChanged += delegate { QueuePreviewRefresh(); };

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
            selectedList = list;
            selectedSubtask = subtask;
            this.selectedCount = selectedCount;
            availableTags = tags;
            editButton.Enabled = task != null && EditingTask == null;
            SetEditCaption();
            previewDirty = true;
            QueuePreviewRefresh();
        }

        private void QueuePreviewRefresh()
        {
            if (!previewDirty || refreshQueued || !detailsHost.Visible || !IsHandleCreated || Disposing)
            {
                return;
            }
            refreshQueued = true;
            BeginInvoke((MethodInvoker)RefreshPreview);
        }

        private void RefreshPreview()
        {
            refreshQueued = false;
            if (!previewDirty || !detailsHost.Visible || Disposing)
            {
                return;
            }
            previewDirty = false;
            previewText.Clear();
            previewStyles.Clear();
            detailIcons.Clear();
            details.ClearTagSwatches();
            TodoItem task = selectedTask;
            TodoList list = selectedList;
            TodoSubtask subtask = selectedSubtask;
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
                    WriteTags(availableTags.Where(tag => task.TagIds.Contains(tag.Id)).ToArray());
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
            }
            RenderPreview(task != null);
        }

        private void RenderPreview(bool spaceParagraphs)
        {
            IntPtr handle = details.Handle;
            renderingPreview = true;
            SendMessage(handle, SetRedrawMessage, IntPtr.Zero, IntPtr.Zero);
            try
            {
                details.Text = previewText.ToString();
                details.SelectAll();
                details.SelectionFont = details.Font;
                details.SelectionColor = details.ForeColor;
                details.SelectionBackColor = details.BackColor;
                if (spaceParagraphs)
                {
                    ApplyDetailSpacing();
                }
                foreach (TextStyle style in previewStyles)
                {
                    details.Select(style.Start, style.Length);
                    if (style.Font != null)
                    {
                        details.SelectionFont = style.Font;
                    }
                    if (!style.Foreground.IsEmpty)
                    {
                        details.SelectionColor = style.Foreground;
                        details.SelectionBackColor = style.Background;
                    }
                }
                details.Select(0, 0);
                details.ScrollToCaret();
            }
            finally
            {
                SendMessage(handle, SetRedrawMessage, new IntPtr(1), IntPtr.Zero);
                renderingPreview = false;
                details.Invalidate();
                iconColumn.Invalidate();
            }
        }

        private void ApplyDetailSpacing()
        {
            var format = new ParagraphFormat
            {
                Size = Marshal.SizeOf(typeof(ParagraphFormat)),
                Mask = SpaceAfterMask,
                SpaceAfter = DetailSpacingTwips
            };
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
                details.MarkTagSwatch(previewText.Length, tag.ColorIndex);
                Write(TagSwatchSpace, details.Font);

                if (!SystemInformation.HighContrast)
                {
                    Color background = TagPalette.GetTextBackground(color, details.BackColor, true);
                    Write(tag.ToString(), details.Font, color, background.IsEmpty ? details.BackColor : background);
                }
                else
                {
                    Write(tag.ToString(), details.Font);
                }
            }
            Write("\n", details.Font);
        }

        private void AddDetailIcon(string iconKey)
        {
            detailIcons.Add(new KeyValuePair<int, Image>(previewText.Length, ListIconCatalog.GetImage(iconKey)));
        }

        private void InvalidateDetailIcons(object sender, EventArgs e)
        {
            if (!renderingPreview)
            {
                iconColumn.Invalidate();
            }
        }

        private void RefreshScrolledDetails(object sender, EventArgs e)
        {
            if (renderingPreview || !detailsHost.Visible)
            {
                return;
            }

            details.Invalidate();
            iconColumn.Invalidate();
            // Present the native text, inline swatches, and icon gutter before the next scroll message.
            details.Update();
            iconColumn.Update();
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

        private void Write(string text, Font font, Color foreground = default(Color), Color background = default(Color))
        {
            if (text.IndexOf('\r') >= 0)
            {
                text = text.Replace("\r\n", "\n").Replace('\r', '\n');
            }
            if (font != details.Font || !foreground.IsEmpty)
            {
                previewStyles.Add(new TextStyle
                {
                    Start = previewText.Length,
                    Length = text.Length,
                    Font = font != details.Font ? font : null,
                    Foreground = foreground,
                    Background = background
                });
            }
            previewText.Append(text);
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

        private sealed class DetailsIconColumn : Panel
        {
            internal DetailsIconColumn()
            {
                DoubleBuffered = true;
            }
        }

        private sealed class DetailsTextBox : RichTextBox
        {
            private const int PaintMessage = 0x000F;
            private const int ScrollMessage = 0x00B5; // EM_SCROLL
            private const int LineScrollMessage = 0x00B6; // EM_LINESCROLL
            private const int ScrollCaretMessage = 0x00B7; // EM_SCROLLCARET
            private const int VerticalScrollMessage = 0x0115; // WM_VSCROLL
            private const int MouseWheelMessage = 0x020A; // WM_MOUSEWHEEL
            private const int SetScrollPositionMessage = 0x0400 + 222; // EM_SETSCROLLPOS
            private const int PrintMessage = 0x0317;
            private const int PrintClientMessage = 0x0318;
            private const int PrintClient = 0x0004;
            private readonly List<KeyValuePair<int, int>> tagSwatches = new List<KeyValuePair<int, int>>();
            private int messageDepth;
            private bool scrollPending;
            internal event EventHandler ViewportScrolled;

            internal void ClearTagSwatches()
            {
                tagSwatches.Clear();
            }

            internal void MarkTagSwatch(int characterIndex, int colorIndex)
            {
                tagSwatches.Add(new KeyValuePair<int, int>(characterIndex, colorIndex));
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
                scrollPending = true;
                base.OnVScroll(e);
            }

            protected override void WndProc(ref Message message)
            {
                bool scrollbarStep = message.Msg == VerticalScrollMessage;
                messageDepth++;
                try
                {
                    base.WndProc(ref message);
                    scrollPending |= scrollbarStep || message.Msg == MouseWheelMessage ||
                        message.Msg == ScrollMessage || message.Msg == LineScrollMessage ||
                        message.Msg == ScrollCaretMessage || message.Msg == SetScrollPositionMessage;
                    PaintSwatchesAfterNative(ref message);
                }
                finally
                {
                    messageDepth--;
                }

                // The scrollbar keeps the outer mouse message open while it sends each step of the drag.
                // A completed WM_VSCROLL can be painted immediately, even inside that loop.
                if (scrollPending && (messageDepth == 0 || scrollbarStep))
                {
                    scrollPending = false;
                    EventHandler handler = ViewportScrolled;
                    if (handler != null)
                    {
                        handler(this, EventArgs.Empty);
                    }
                }
            }

            private void PaintSwatchesAfterNative(ref Message message)
            {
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
