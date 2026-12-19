using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Taskinator
{
    public partial class MainForm
    {
        private sealed class ListGroupTitle
        {
            private readonly TextId caption;

            internal ListGroupTitle(TextId caption)
            {
                this.caption = caption;
            }

            public override string ToString()
            {
                return L10n.Get(caption);
            }
        }

        private sealed class SidebarListBox : BufferedListBox
        {
            private const int LeftButtonDownMessage = 0x0201;
            private const int LeftButtonDoubleClickMessage = 0x0203;
            private const int ContextMenuMessage = 0x007B;
            private int previousSelection = NoMatches;

            // Keeps headings out of the selection during native keyboard navigation.
            protected override void OnSelectedIndexChanged(EventArgs e)
            {
                int index = SelectedIndex;
                if (index >= 0 && Items[index] is ListGroupTitle)
                {
                    bool moveUp = index > 0 && (index < previousSelection || index == Items.Count - 1);
                    SelectedIndex = moveUp ? index - 1 : index + 1;
                    return;
                }

                previousSelection = index;
                base.OnSelectedIndexChanged(e);
            }

            // Leaves headings inert and limits mouse context menus to user lists.
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == LeftButtonDownMessage || m.Msg == LeftButtonDoubleClickMessage ||
                    (m.Msg == ContextMenuMessage && m.LParam != new IntPtr(-1)))
                {
                    int position = m.LParam.ToInt32();
                    Point point = new Point(unchecked((short)position), unchecked((short)(position >> 16)));
                    bool contextMenu = m.Msg == ContextMenuMessage;
                    int row = RowAtPoint(this, contextMenu ? PointToClient(point) : point);
                    if (row >= 0 && (contextMenu ? !(Items[row] is TodoList) : Items[row] is ListGroupTitle))
                    {
                        return;
                    }
                }
                base.WndProc(ref m);
            }
        }

        private sealed class MetaList
        {
            internal readonly TextId Caption;
            internal readonly string IconKey;

            // Stores the localized caption key and icon for a built-in task view.
            internal MetaList(TextId caption, string iconKey)
            {
                Caption = caption;
                IconKey = iconKey;
            }

            // Returns the localized caption shown in the list selector.
            public override string ToString()
            {
                return L10n.Get(Caption);
            }
        }

        private static readonly MetaList[] MetaLists =
        {
            new MetaList(TextId.MetaAllTasks, "186.png"),
            new MetaList(TextId.MetaCompletedTasks, "102.png"),
            new MetaList(TextId.MetaToday, "025.png"),
            new MetaList(TextId.MetaThisWeek, "026.png")
        };

        private DateTime taskViewDate;

        private MetaList CurrentMetaList
        {
            get { return listsListBox.SelectedItem as MetaList; }
        }

        // Collects the tasks that belong in the requested built-in view.
        internal static IEnumerable<TodoItem> GetMetaTasks(IEnumerable<TodoList> lists, TextId view, DateTime today)
        {
            IEnumerable<TodoItem> tasks = lists.SelectMany(list => list.Items);
            switch (view)
            {
                case TextId.MetaAllTasks:
                    return tasks.Where(task => !task.IsComplete);
                case TextId.MetaCompletedTasks:
                    return tasks.Where(task => task.IsComplete);
                case TextId.MetaToday:
                    return TasksScheduledBetween(tasks, today, 1);
                case TextId.MetaThisWeek:
                    int daysSinceMonday = ((int)today.DayOfWeek + 6) % 7;
                    return TasksScheduledBetween(tasks, today.AddDays(-daysSinceMonday), 7);
                default:
                    return tasks.OrderBy(task => task.IsComplete);
            }
        }

        // Filters tasks by their scheduled local date within the given range.
        private static IEnumerable<TodoItem> TasksScheduledBetween(IEnumerable<TodoItem> tasks, DateTime start, int days)
        {
            DateTime end = start.AddDays(days);
            return tasks.Where(task =>
            {
                if (task.IsComplete || !task.ReminderUtc.HasValue)
                {
                    return false;
                }
                DateTime scheduled = task.ReminderUtc.Value.ToLocalTime();
                return scheduled >= start && scheduled < end;
            }).OrderBy(task => task.ReminderUtc);
        }

        // Reloads the active date-based view when the local date changes.
        private void RefreshDatedMetaList()
        {
            if (taskViewDate == DateTime.Today || draggedRow != null)
            {
                return;
            }
            MetaList metaList = CurrentMetaList;
            if (metaList == null || (metaList.Caption != TextId.MetaToday && metaList.Caption != TextId.MetaThisWeek))
            {
                taskViewDate = DateTime.Today;
                listsListBox.Invalidate();
                return;
            }

            TodoItem[] selected = tasksListBox.SelectedTasks();
            TaskListBox.SubtaskRow child = tasksListBox.SelectedSubtask;
            int top = tasksListBox.TopIndex;
            LoadTasks();
            if (child == null)
            {
                RestoreTaskSelection(selected, top);
            }
            else
            {
                SelectTask(child.Parent, child.Subtask);
            }
        }

        // Lets the user choose a regular list for a new task in a built-in view.
        private TodoList ChooseTaskDestination()
        {
            if (store.Lists.Count == 1)
            {
                return store.Lists[0];
            }

            string caption = L10n.Get(TextId.ChooseTaskList);
            using (Form dialog = new Form
            {
                Text = L10n.Get(TextId.NewTask),
                Font = Font,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(320, 100),
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false
            })
            {
                ThemeStyle.StyleDialog(dialog);
                ComboBox lists = new ComboBox
                {
                    AccessibleName = caption,
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    Bounds = new Rectangle(12, 31, 296, 22)
                };
                lists.Items.AddRange(store.Lists.ToArray());
                lists.SelectedIndex = 0;
                Button ok = new ThemeButton
                {
                    Text = L10n.Get(TextId.OK), DialogResult = DialogResult.OK,
                    Bounds = new Rectangle(149, 63, 76, 25)
                };
                Button cancel = new ThemeButton
                {
                    Text = L10n.Get(TextId.Cancel), DialogResult = DialogResult.Cancel,
                    Bounds = new Rectangle(232, 63, 76, 25)
                };
                dialog.Controls.Add(new Label { Text = caption, AutoSize = true, Location = new Point(12, 10) });
                dialog.Controls.AddRange(new Control[] { lists, ok, cancel });
                dialog.AcceptButton = ok;
                dialog.CancelButton = cancel;
                return dialog.ShowDialog(this) == DialogResult.OK ? (TodoList)lists.SelectedItem : null;
            }
        }
    }
}
