using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Taskinator
{
    public partial class MainForm
    {
        private readonly ToolStripMenuItem trayAddWidgetItem = new ToolStripMenuItem();
        private readonly Dictionary<WidgetSettings, WidgetForm> widgetWindows = new Dictionary<WidgetSettings, WidgetForm>();
        private bool widgetRefreshQueued;

        private void InitializeWidgetMenu()
        {
            trayAddWidgetItem.Image = ListIconCatalog.GetImage("178.png");
            trayAddWidgetItem.DropDownOpening += delegate
            {
                foreach (ToolStripItem oldItem in trayAddWidgetItem.DropDownItems.Cast<ToolStripItem>().ToArray())
                {
                    trayAddWidgetItem.DropDownItems.Remove(oldItem);
                    oldItem.Dispose();
                }
                if (store.Lists.Count == 0)
                {
                    trayAddWidgetItem.DropDownItems.Add(new ToolStripMenuItem(L10n.Get(TextId.SelectOrCreateList)) { Enabled = false });
                }
                foreach (TodoList list in store.Lists)
                {
                    var item = new ToolStripMenuItem(list.Name, ListIconCatalog.GetImage(list.IconKey));
                    string listId = list.Id;
                    item.Click += delegate { CreateWidget(listId); };
                    trayAddWidgetItem.DropDownItems.Add(item);
                }
            };
            // A placeholder ensures the native menu displays its submenu arrow before opening.
            trayAddWidgetItem.DropDownItems.Add(new ToolStripMenuItem());
            trayMenu.Items.Add(trayAddWidgetItem);
        }

        private void CreateWidget(string listId)
        {
            TodoList list = store.Lists.Find(item => item.Id == listId);
            if (list == null)
            {
                return;
            }
            var settings = new WidgetSettings { ListId = listId };
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            int offset = widgetWindows.Count % 6 * 24;
            settings.X = area.Right - settings.Width - 16 - offset;
            settings.Y = area.Top + 16 + offset;
            store.Widgets.Add(settings);
            if (TrySaveData(store, delegate { store.Widgets.Remove(settings); }))
            {
                ShowWidget(settings, list);
            }
        }

        private void RestoreWidgets()
        {
            foreach (WidgetSettings settings in store.Widgets)
            {
                TodoList list = store.Lists.Find(item => item.Id == settings.ListId);
                if (list != null)
                {
                    ShowWidget(settings, list);
                }
            }
        }

        private void ShowWidget(WidgetSettings settings, TodoList list)
        {
            var widget = new WidgetForm(settings);
            widgetWindows.Add(settings, widget);
            widget.TaskCompletionRequested += task =>
            {
                if (store.Lists.Any(source => source.Id == settings.ListId && source.Items.Contains(task)))
                {
                    SetTasksComplete(new[] { task }, !task.IsComplete, true);
                }
            };
            widget.SubtaskCompletionRequested += child =>
            {
                if (store.Lists.Any(source => source.Id == settings.ListId && source.Items.Contains(child.Parent)) &&
                    child.Parent.Subtasks.Contains(child.Subtask))
                {
                    SetSubtaskComplete(child, !child.Subtask.IsComplete);
                }
            };
            widget.AddTaskRequested += delegate { AddWidgetTask(widget); };
            widget.LayoutPreferencesChanged += ScheduleDetailsPreferencesSave;
            widget.FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (exitRequested || e.CloseReason != CloseReason.UserClosing)
                {
                    return;
                }
                int index = store.Widgets.IndexOf(settings);
                if (index >= 0)
                {
                    store.Widgets.RemoveAt(index);
                    e.Cancel = !TrySaveData(store, delegate { store.Widgets.Insert(index, settings); });
                }
            };
            widget.FormClosed += delegate { widgetWindows.Remove(settings); };
            widget.RefreshList(list, store);
            widget.Show();
        }

        private void AddWidgetTask(WidgetForm widget)
        {
            using (var editor = new TaskEditorForm(null, store.Tags))
            {
                while (editor.ShowDialog(widget) == DialogResult.OK)
                {
                    TodoList list = store.Lists.Find(item => item.Id == widget.Settings.ListId);
                    if (list == null)
                    {
                        return;
                    }
                    TodoItem task = ReadTaskEditor(new TodoItem(), editor);
                    list.Items.Add(task);
                    if (TrySaveData(store, delegate { list.Items.Remove(task); }))
                    {
                        RefreshMainTasksPreservingSelection();
                        return;
                    }
                }
            }
        }

        // Defers refresh until the operation that saved the store has finished updating its own controls.
        private void QueueWidgetRefresh()
        {
            if (widgetRefreshQueued || widgetWindows.Count == 0 || !IsHandleCreated || exitRequested || IsDisposed)
            {
                return;
            }
            widgetRefreshQueued = true;
            BeginInvoke((MethodInvoker)delegate
            {
                widgetRefreshQueued = false;
                if (exitRequested || IsDisposed)
                {
                    return;
                }
                foreach (KeyValuePair<WidgetSettings, WidgetForm> entry in widgetWindows.ToArray())
                {
                    TodoList list = store.Lists.Find(item => item.Id == entry.Key.ListId);
                    if (list != null && !entry.Value.IsDisposed)
                    {
                        entry.Value.RefreshList(list, store);
                    }
                }
            });
        }

        private void RemoveWidgetsForList(string listId)
        {
            foreach (WidgetSettings settings in store.Widgets.Where(item => item.ListId == listId).ToArray())
            {
                store.Widgets.Remove(settings);
                WidgetForm widget;
                if (widgetWindows.TryGetValue(settings, out widget))
                {
                    widgetWindows.Remove(settings);
                    widget.Dispose();
                }
            }
        }

        private void DisposeWidgets()
        {
            foreach (WidgetForm widget in widgetWindows.Values.ToArray())
            {
                widget.Dispose();
            }
            widgetWindows.Clear();
        }

        private void RefreshMainTasksPreservingSelection()
        {
            TodoItem[] selected = tasksListBox.SelectedTasks();
            TaskListBox.SubtaskRow selectedChild = tasksListBox.SelectedSubtask;
            int top = tasksListBox.TopIndex;
            LoadTasks();
            if (selectedChild != null)
            {
                int row = tasksListBox.Items.IndexOf(selectedChild.Parent);
                if (row >= 0 && tasksWithExpandedSubtasks.Contains(selectedChild.Parent.Id))
                {
                    int childIndex = selectedChild.Parent.Subtasks.IndexOf(selectedChild.Subtask);
                    if (childIndex >= 0)
                    {
                        tasksListBox.SelectOnly(row + 1 + childIndex);
                        tasksListBox.TopIndex = Math.Min(top, tasksListBox.Items.Count - 1);
                        return;
                    }
                }
            }
            RestoreTaskSelection(selected, top);
        }
    }
}
