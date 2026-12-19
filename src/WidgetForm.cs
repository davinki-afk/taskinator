using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Taskinator
{
    internal sealed class WidgetForm : Form
    {
        private readonly TaskListBox tasks = new TaskListBox { SelectionMode = SelectionMode.One };
        private readonly ThemeButton addButton = new ThemeButton { AutoSize = true };
        private readonly CheckBox topmostCheckBox = new CheckBox { AutoSize = true, Margin = new Padding(6, 6, 3, 3) };
        private readonly HashSet<string> expandedTasks = new HashSet<string>();
        private bool completedExpanded = true;
        private bool layoutReady;
        private TodoList currentList;
        private TodoStore currentStore;

        internal WidgetSettings Settings { get; private set; }
        internal event Action<TodoItem> TaskCompletionRequested;
        internal event Action<TaskListBox.SubtaskRow> SubtaskCompletionRequested;
        internal event Action AddTaskRequested;
        internal event Action LayoutPreferencesChanged;

        internal WidgetForm(WidgetSettings settings)
        {
            Settings = settings;
            Font = new Font("Tahoma", 8.25F);
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            MinimumSize = new Size(240, 150);
            MaximizeBox = false;
            MinimizeBox = false;
            TopMost = settings.AlwaysOnTop;
            topmostCheckBox.Checked = settings.AlwaysOnTop;
            RestoreLayout();

            FlowLayoutPanel footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(3)
            };
            footer.Controls.Add(addButton);
            footer.Controls.Add(topmostCheckBox);
            Controls.Add(new ThemeFrame(tasks) { Dock = DockStyle.Fill });
            Controls.Add(footer);
            ThemeStyle.StyleDialog(this);

            addButton.Click += delegate
            {
                if (AddTaskRequested != null)
                {
                    AddTaskRequested();
                }
            };
            topmostCheckBox.CheckedChanged += delegate
            {
                TopMost = topmostCheckBox.Checked;
                RememberLayout();
            };
            tasks.CompletionRequested += task =>
            {
                task = task ?? tasks.SelectedTasks().FirstOrDefault();
                if (task != null && TaskCompletionRequested != null)
                {
                    TaskCompletionRequested(task);
                }
            };
            tasks.SubtaskCompletionRequested += child =>
            {
                if (SubtaskCompletionRequested != null)
                {
                    SubtaskCompletionRequested(child);
                }
            };
            tasks.SubtasksToggled += task =>
            {
                bool expanded = expandedTasks.Add(task.Id);
                if (!expanded)
                {
                    expandedTasks.Remove(task.Id);
                }
                tasks.SetSubtaskRows(tasks.Items.IndexOf(task), task, expanded);
            };
            tasks.CompletedSectionToggled += delegate
            {
                completedExpanded = !completedExpanded;
                RefreshList(currentList, currentStore);
            };
        }

        internal void RefreshList(TodoList list, TodoStore store)
        {
            currentList = list;
            currentStore = store;
            Text = list.Name;
            addButton.Text = L10n.Get(TextId.CreateTask);
            topmostCheckBox.Text = L10n.Get(TextId.WidgetAlwaysOnTop);
            tasks.AccessibleName = L10n.Get(TextId.Tasks);
            ThemeStyle.ApplyTo(this);

            TodoItem selected = tasks.SelectedItem as TodoItem;
            TaskListBox.SubtaskRow selectedChild = tasks.SelectedSubtask;
            int top = tasks.TopIndex;
            tasks.BeginUpdate();
            try
            {
                tasks.Items.Clear();
                tasks.ShowDescriptions = store.ShowTaskDescriptions;
                tasks.ShowSubtaskProgress = store.ShowTaskSubtaskProgress;
                tasks.ShowTags = store.ShowTaskTags;
                tasks.ShowReminders = store.ShowTaskReminders;
                tasks.ShowSources = false;
                tasks.SetTags(store.Tags);
                expandedTasks.RemoveWhere(id => !list.Items.Any(task => task.Id == id && task.Subtasks.Count > 0));
                foreach (TodoItem task in list.Items.Where(task => !task.IsComplete))
                {
                    AddTaskRows(task);
                }
                List<TodoItem> completed = list.Items.FindAll(task => task.IsComplete);
                if (completed.Count > 0)
                {
                    tasks.Items.Add(new TaskListBox.CompletedTasksHeader(completed, store.ShowSeparateSubtaskCount, completedExpanded));
                    if (completedExpanded)
                    {
                        foreach (TodoItem task in completed)
                        {
                            AddTaskRows(task);
                        }
                    }
                }
                for (int i = 0; i < tasks.Items.Count; i++)
                {
                    TodoItem task = tasks.Items[i] as TodoItem;
                    TaskListBox.SubtaskRow child = tasks.Items[i] as TaskListBox.SubtaskRow;
                    if ((selected != null && task != null && task.Id == selected.Id) ||
                        (selectedChild != null && child != null && child.Subtask == selectedChild.Subtask))
                    {
                        tasks.SelectedIndex = i;
                        break;
                    }
                }
                if (tasks.Items.Count > 0)
                {
                    tasks.TopIndex = Math.Max(0, Math.Min(top, tasks.Items.Count - 1));
                }
            }
            finally
            {
                tasks.EndUpdate();
            }
        }

        private void AddTaskRows(TodoItem task)
        {
            tasks.Items.Add(task);
            if (expandedTasks.Contains(task.Id))
            {
                foreach (TodoSubtask child in task.Subtasks)
                {
                    tasks.Items.Add(new TaskListBox.SubtaskRow(task, child));
                }
            }
        }

        private void RestoreLayout()
        {
            Rectangle requested = new Rectangle(Settings.X, Settings.Y, Math.Max(MinimumSize.Width, Settings.Width),
                Math.Max(MinimumSize.Height, Settings.Height));
            Rectangle area = Screen.FromRectangle(requested).WorkingArea;
            Size = new Size(Math.Max(MinimumSize.Width, Math.Min(area.Width, requested.Width)),
                Math.Max(MinimumSize.Height, Math.Min(area.Height, requested.Height)));
            Location = new Point(Math.Max(area.Left, Math.Min(requested.X, area.Right - Width)),
                Math.Max(area.Top, Math.Min(requested.Y, area.Bottom - Height)));
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            layoutReady = true;
            RememberLayout();
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            RememberLayout();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            RememberLayout();
        }

        private void RememberLayout()
        {
            if (!layoutReady || WindowState != FormWindowState.Normal)
            {
                return;
            }
            if (Settings.X == Left && Settings.Y == Top && Settings.Width == Width &&
                Settings.Height == Height && Settings.AlwaysOnTop == TopMost)
            {
                return;
            }
            Settings.X = Left;
            Settings.Y = Top;
            Settings.Width = Width;
            Settings.Height = Height;
            Settings.AlwaysOnTop = TopMost;
            if (LayoutPreferencesChanged != null)
            {
                LayoutPreferencesChanged();
            }
        }
    }
}
