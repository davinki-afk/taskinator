using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Taskinator
{
    public partial class MainForm : Form
    {
        private const int SectionHeaderHeight = 26;
        private const int ListRowHeight = 24;
        private const int ListActionsHeight = 31;
        private const int TaskDetailsMinimumWidth = 205;
        private const int TaskListMinimumWidth = 145;
        private const int ListColumnMinimumWidth = 120;
        private const int MinimumWindowWidth = 640;
        private const int MinimumWindowWidthWithoutDetails = 460;
        private const int MinimumWindowHeight = 310;
        private const int ReminderDisplayMilliseconds = 10000;

        private readonly Storage storage;
        private readonly Icon applicationIcon;
        private readonly NotifyIcon trayIcon = new NotifyIcon();
        private readonly ContextMenuStrip trayMenu = new ContextMenuStrip();
        private readonly ContextMenuStrip applicationMenu = new ContextMenuStrip();
        private readonly ContextMenuStrip listMoveMenu = new ContextMenuStrip();
        private readonly ContextMenuStrip taskMoveMenu = new ContextMenuStrip();
        private readonly Timer reminderTimer = new Timer();
        private readonly Timer detailsPreferencesTimer = new Timer { Interval = 350 };
        private readonly Stopwatch lastReminder = new Stopwatch();
        private readonly Dictionary<ToolStripItem, TextId> actionText = new Dictionary<ToolStripItem, TextId>();
        private readonly Dictionary<TextId, Action> shortcutCommands = new Dictionary<TextId, Action>();
        private readonly Dictionary<Keys, Action> activeShortcuts = new Dictionary<Keys, Action>();
        private Dictionary<TextId, Keys> shortcuts = new Dictionary<TextId, Keys>();
        private readonly HashSet<string> expandedCompletedLists = new HashSet<string>();
        private readonly HashSet<string> tasksWithExpandedSubtasks = new HashSet<string>();
        private readonly ThemeToolbarRenderer themeToolbarRenderer = new ThemeToolbarRenderer();
        private static readonly bool LegacyWindowPainting = Environment.OSVersion.Version.Major < 6;
        private bool inSizeMove;
        private Rectangle toolbarBounds;
        private bool exitRequested;
        private bool resourcesDisposed;
        private bool windowLayoutRestored;
        private TodoStore store;
        private ListBox listsListBox;
        private bool loadingLists;
        private TaskListBox tasksListBox;
        private TaskDetailsPanel taskDetailsPanel;
        private bool detailsSelectionChangeQueued;
        private bool finishingPanelEdit;
        private Panel detailsColumn;
        private Splitter detailsSplitter;
        private ToolStrip topStrip;
        private ToolStripContainer toolbarContainer;
        private MenuStrip mainMenu;
        private ToolStripButton taskDetailsButton;
        private ToolStripItem trayOpenItem;
        private ToolStripItem trayExitItem;
        private Bitmap trayOpenImage;
        private Label listColumnTitleLabel;
        private Label listTitleLabel;
        private bool toolbarTargetsTasks;
        private ToolStripSplitButton createMenuButton;
        private ToolStripSplitButton editMenuButton;
        private ToolStripSplitButton deleteMenuButton;
        private ToolStripMenuItem createListMenuItem;
        private ToolStripMenuItem renameListMenuItem;
        private ToolStripMenuItem deleteListMenuItem;
        private ToolStripMenuItem addTaskMenuItem;
        private ToolStripMenuItem editTaskMenuItem;
        private ToolStripMenuItem deleteTaskMenuItem;
        private ToolStripButton addSubtaskButton;
        private ToolStripButton deleteCompletedTasksButton;
        private SplitContainer mainSplit;

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                if (inSizeMove)
                {
                    parameters.ExStyle |= ThemeStyle.CompositedWindowStyle;
                }
                return parameters;
            }
        }

        // Opens the standard Windows About dialog.
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern int ShellAboutW(IntPtr window, StringBuilder app, string credits, IntPtr icon);

        // Initializes the main window, loads saved data, and sets up the tray and reminders.
        public MainForm()
        {
            storage = new Storage();
            string loadError;
            store = storage.Load(out loadError);
            L10n.SetLanguage(store.Language);
            ThemeStyle.Select(store.Theme);
            using (Stream stream = typeof(MainForm).Assembly.GetManifestResourceStream("Taskinator.taskinator.ico"))
            {
                applicationIcon = new Icon(stream);
            }
            InitializeComponent();
            InitializeTray();
            ApplyLanguage();
            ApplyTheme();
            LoadLists(null);
            RestoreWindowSize();

            if (loadError != null)
            {
                MessageBox.Show(
                    this,
                    L10n.Get(TextId.LoadFailed) + "\r\n\r\n" + loadError,
                    Program.AppName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            else
            {
                UpdateWindowsStartup(store.StartWithWindows, false);
            }
        }

        // Builds the controls and wires the main window's events.
        private void InitializeComponent()
        {
            Font = new Font("Tahoma", 8.25F);
            MinimumSize = new Size(MinimumWindowWidth, MinimumWindowHeight);
            Size = new Size(TodoStore.DefaultWindowWidth, TodoStore.DefaultWindowHeight);
            StartPosition = FormStartPosition.CenterScreen;
            Icon = applicationIcon;

            topStrip = new ToolStrip();
            topStrip.GripStyle = ToolStripGripStyle.Visible;
            topStrip.RenderMode = ToolStripRenderMode.System;
            topStrip.Font = Font;
            topStrip.Dock = DockStyle.None;
            topStrip.Stretch = false;
            topStrip.Padding = new Padding(2, 1, 2, 1);
            topStrip.GripMargin = new Padding(2, 1, 3, 1);
            topStrip.ImageScalingSize = new Size(16, 16);
            topStrip.TextDirection = ToolStripTextDirection.Horizontal;
            topStrip.ParentChanged += delegate { ApplyToolbarDisplayMode(); };
            topStrip.SizeChanged += delegate { UpdateToolbarMinimumWindowSize(); };

            createListMenuItem = CreateMenuItem(TextId.CreateList, NewListButton_Click);
            addTaskMenuItem = CreateMenuItem(TextId.CreateTask, AddTaskButton_Click);
            createMenuButton = CreateToolbarMenu(ActionGlyph.Plus, TextId.Add, createListMenuItem, addTaskMenuItem);
            topStrip.Items.Add(createMenuButton);

            renameListMenuItem = CreateMenuItem(TextId.RenameList, RenameListButton_Click);
            editTaskMenuItem = CreateMenuItem(TextId.EditTask, EditTaskButton_Click);
            editMenuButton = CreateToolbarMenu(ActionGlyph.Pencil, TextId.Edit, renameListMenuItem, editTaskMenuItem);
            topStrip.Items.Add(editMenuButton);

            deleteListMenuItem = CreateMenuItem(TextId.DeleteList, DeleteListButton_Click);
            deleteTaskMenuItem = CreateMenuItem(TextId.DeleteTask, DeleteTaskButton_Click);
            deleteMenuButton = CreateToolbarMenu(ActionGlyph.Cross, TextId.Delete, deleteListMenuItem, deleteTaskMenuItem);
            topStrip.Items.Add(deleteMenuButton);

            addSubtaskButton = new ToolStripButton
            {
                DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
                TextAlign = ContentAlignment.MiddleLeft,
                ImageAlign = ContentAlignment.MiddleLeft,
                Image = ListIconCatalog.GetImage("113.png"),
                AutoToolTip = false,
                Available = false
            };
            addSubtaskButton.Click += AddSubtaskButton_Click;
            actionText.Add(addSubtaskButton, TextId.AddSubtask);
            topStrip.Items.Add(addSubtaskButton);

            deleteCompletedTasksButton = new ToolStripButton
            {
                DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
                TextAlign = ContentAlignment.MiddleLeft,
                ImageAlign = ContentAlignment.MiddleLeft,
                Image = ActionButton.GetGlyphImage(ActionGlyph.Eraser),
                AutoToolTip = false
            };
            deleteCompletedTasksButton.Click += DeleteCompletedTasksButton_Click;
            actionText.Add(deleteCompletedTasksButton, TextId.DeleteCompletedTasks);
            topStrip.Items.Add(deleteCompletedTasksButton);
            topStrip.Items.Add(new ToolStripSeparator());

            taskDetailsButton = new ToolStripButton
            {
                DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
                TextAlign = ContentAlignment.MiddleLeft,
                ImageAlign = ContentAlignment.MiddleLeft,
                Image = ListIconCatalog.GetImage("169.png"),
                AutoToolTip = false
            };
            taskDetailsButton.Click += delegate { SetTaskDetailsVisibility(!store.ShowTaskDetails); };
            topStrip.Items.Add(taskDetailsButton);

            InitializeApplicationMenus();

            toolbarContainer = new ToolStripContainer
            {
                Dock = DockStyle.Fill,
                TopToolStripPanelVisible = true,
                BottomToolStripPanelVisible = true,
                LeftToolStripPanelVisible = true,
                RightToolStripPanelVisible = true
            };
            foreach (ToolStripPanel panel in GetToolbarPanels())
            {
                panel.ContextMenuStrip = applicationMenu;
            }
            topStrip.ContextMenuStrip = applicationMenu;
            toolbarContainer.ContentPanel.ContextMenuStrip = applicationMenu;

            Panel mainContent = new ThemeWorkspacePanel();
            mainContent.Dock = DockStyle.Fill;
            mainContent.Padding = new Padding(5, 0, 5, 5);
            mainSplit = new SplitContainer();
            mainSplit.Dock = DockStyle.Fill;
            mainSplit.FixedPanel = FixedPanel.Panel1;
            mainSplit.Paint += delegate(object sender, PaintEventArgs e)
            {
                ThemeStyle theme = ThemeStyle.Current;
                if (theme != null)
                {
                    theme.PaintWorkspace(e.Graphics, mainSplit, mainSplit.SplitterRectangle);
                }
            };
            mainContent.Controls.Add(mainSplit);
            toolbarContainer.ContentPanel.Controls.Add(mainContent);
            Controls.Add(toolbarContainer);
            Controls.Add(mainMenu);
            MainMenuStrip = mainMenu;
            RestoreToolbarPosition();
            topStrip.EndDrag += Toolbar_EndDrag;

            listColumnTitleLabel = CreateSectionTitle();
            Panel listColumnHeader = new ThemeHeader { Dock = DockStyle.Top, Height = SectionHeaderHeight };
            listColumnHeader.Controls.Add(listColumnTitleLabel);

            listsListBox = new SidebarListBox
            {
                BackColor = SystemColors.Window,
                ForeColor = SystemColors.WindowText,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                IntegralHeight = false,
                ItemHeight = ListRowHeight
            };
            listsListBox.DrawItem += ListsListBox_DrawItem;
            listsListBox.Enter += delegate { SetToolbarTarget(false); };
            listsListBox.MouseDown += delegate { SetToolbarTarget(false); };
            listsListBox.SelectedIndexChanged += ListsListBox_SelectedIndexChanged;
            mainSplit.Panel1.Controls.Add(new ThemeFrame(listsListBox) { Dock = DockStyle.Fill, TabIndex = 0 });
            mainSplit.Panel1.Controls.Add(listColumnHeader);

            Panel tasksHeader = new ThemeHeader();
            tasksHeader.Dock = DockStyle.Top;
            tasksHeader.Height = SectionHeaderHeight;

            listTitleLabel = CreateSectionTitle();
            tasksHeader.Controls.Add(listTitleLabel);

            tasksListBox = new TaskListBox { SelectionMode = SelectionMode.MultiExtended };
            tasksListBox.Enter += delegate { SetToolbarTarget(true); };
            tasksListBox.MouseDown += delegate { SetToolbarTarget(true); };
            tasksListBox.CompletionRequested += TasksListBox_CompletionRequested;
            tasksListBox.SubtaskCompletionRequested += child => SetSubtaskComplete(child, !child.Subtask.IsComplete);
            tasksListBox.CompletedSectionToggled += TasksListBox_CompletedSectionToggled;
            tasksListBox.SubtasksToggled += TasksListBox_SubtasksToggled;
            tasksListBox.SelectedIndexChanged += TasksListBox_SelectedIndexChanged;
            tasksListBox.TaskActivated += EditTaskButton_Click;
            tasksListBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyData == Keys.Delete)
                {
                    e.SuppressKeyPress = true;
                    DeleteTaskButton_Click(sender, e);
                }
            };
            InitializeMoveMenus();
            EnableRowDragging(listsListBox);
            EnableRowDragging(tasksListBox);
            Panel taskColumn = new Panel
            {
                Dock = DockStyle.Fill,
                TabIndex = 0
            };
            taskColumn.Controls.Add(new ThemeFrame(tasksListBox) { Dock = DockStyle.Fill });
            taskColumn.Controls.Add(tasksHeader);
            taskDetailsPanel = new TaskDetailsPanel(CreateSectionTitle(), Font, SectionHeaderHeight, ListActionsHeight);
            taskDetailsPanel.Enter += delegate { SetToolbarTarget(true); };
            taskDetailsPanel.SaveTaskRequested += SavePanelTask;
            taskDetailsPanel.SaveSubtaskRequested += SavePanelSubtask;
            detailsColumn = new Panel
            {
                Dock = DockStyle.Right,
                Width = TodoStore.DefaultTaskDetailsWidth,
                TabIndex = 1,
                Visible = store.ShowTaskDetails
            };
            detailsSplitter = new Splitter
            {
                Dock = DockStyle.Right,
                Width = 5,
                MinSize = TaskDetailsMinimumWidth,
                MinExtra = TaskListMinimumWidth,
                Visible = store.ShowTaskDetails
            };
            detailsSplitter.SplitterMoved += TaskDetailsSplitter_Moved;
            detailsSplitter.Paint += PaintTaskDetailsSplitter;
            detailsPreferencesTimer.Tick += delegate
            {
                detailsPreferencesTimer.Stop();
                SaveData();
            };
            taskDetailsButton.Checked = store.ShowTaskDetails;
            taskDetailsPanel.Dock = DockStyle.Fill;
            detailsColumn.Controls.Add(taskDetailsPanel);
            mainSplit.Panel2.Controls.Add(taskColumn);
            mainSplit.Panel2.Controls.Add(detailsSplitter);
            mainSplit.Panel2.Controls.Add(detailsColumn);
            mainSplit.Panel2.ClientSizeChanged += delegate { ApplyTaskDetailsWidth(); };
            ApplyTaskDetailsWidth();

            FormClosing += MainForm_FormClosing;
            Shown += MainForm_Shown;
        }

        // Keeps application commands in a fixed menu bar and an accessible context menu.
        private void InitializeApplicationMenus()
        {
            mainMenu = new MenuStrip
            {
                Dock = DockStyle.Top,
                GripStyle = ToolStripGripStyle.Hidden,
                Font = Font,
                Padding = new Padding(3, 1, 0, 1)
            };
            applicationMenu.Font = Font;
            mainMenu.Items.Add(CreateMenuItem(TextId.Settings, SettingsMenuButton_Click));
            mainMenu.Items.Add(CreateMenuItem(TextId.Search, SearchButton_Click));
            mainMenu.Items.Add(CreateHelpMenu(true));

            ToolStripMenuItem settings = CreateMenuItem(TextId.Settings, SettingsMenuButton_Click, false);
            settings.Image = ListIconCatalog.GetImage("041.png");
            ToolStripMenuItem search = CreateMenuItem(TextId.Search, SearchButton_Click, false);
            search.Image = ListIconCatalog.GetImage("049.png");
            ToolStripMenuItem help = CreateHelpMenu(false);
            help.Image = ListIconCatalog.GetImage("164.png");
            applicationMenu.Items.AddRange(new ToolStripItem[] { settings, search, help });
            mainMenu.ContextMenuStrip = applicationMenu;
            ContextMenuStrip = applicationMenu;
        }

        private ToolStripMenuItem CreateHelpMenu(bool registerShortcut)
        {
            var help = new ToolStripMenuItem();
            actionText.Add(help, TextId.Help);
            ToolStripMenuItem topics = CreateMenuItem(TextId.HelpTopics, delegate { OpenHelp(); }, false);
            topics.Image = ListIconCatalog.GetImage("164.png");
            ToolStripMenuItem about = CreateMenuItem(TextId.About, delegate { ShowAbout(); }, registerShortcut);
            about.Image = ListIconCatalog.GetImage("088.png");
            help.DropDownItems.AddRange(new ToolStripItem[] { topics, about });
            return help;
        }

        private ToolStripPanel[] GetToolbarPanels()
        {
            return new[] { toolbarContainer.TopToolStripPanel, toolbarContainer.BottomToolStripPanel,
                toolbarContainer.LeftToolStripPanel, toolbarContainer.RightToolStripPanel };
        }

        private void RestoreToolbarPosition()
        {
            ToolStripPanel panel = GetToolbarPanels().FirstOrDefault(candidate => candidate.Dock.ToString() == store.ToolbarDock)
                ?? toolbarContainer.TopToolStripPanel;
            bool vertical = panel.Orientation == Orientation.Vertical;
            int available = vertical ? toolbarContainer.ClientSize.Height : toolbarContainer.ClientSize.Width;
            int maximumOffset = Math.Max(0, available - topStrip.GetPreferredSize(Size.Empty).Width);
            int offset = Math.Max(0, Math.Min(maximumOffset, store.ToolbarOffset));
            Point location = vertical ? new Point(0, offset) : new Point(offset, 0);
            panel.Join(topStrip, location);
            ApplyToolbarDisplayMode();
        }

        private void ApplyToolbarDisplayMode()
        {
            if (IsDisposed || Disposing || resourcesDisposed)
            {
                return;
            }
            ToolStripPanel panel = topStrip.Parent as ToolStripPanel;
            bool vertical = panel != null && panel.Orientation == Orientation.Vertical;
            bool showText = store.ToolbarDisplay == ToolbarDisplayMode.IconsAndText ||
                (store.ToolbarDisplay != ToolbarDisplayMode.IconsOnly && !vertical);
            ToolStripItemDisplayStyle style = showText ? ToolStripItemDisplayStyle.ImageAndText : ToolStripItemDisplayStyle.Image;
            topStrip.SuspendLayout();
            try
            {
                foreach (ToolStripItem item in topStrip.Items)
                {
                    if (!(item is ToolStripSeparator))
                    {
                        item.DisplayStyle = style;
                    }
                }
            }
            finally
            {
                topStrip.ResumeLayout(true);
            }
            UpdateToolbarMinimumWindowSize();
        }

        // Reserves room for the horizontally labeled toolbar when it is docked to a side edge.
        private void UpdateToolbarMinimumWindowSize()
        {
            if (IsDisposed || Disposing || resourcesDisposed)
            {
                return;
            }
            ToolStripPanel panel = topStrip.Parent as ToolStripPanel;
            bool vertical = panel != null && panel.Orientation == Orientation.Vertical;
            int width = store.ShowTaskDetails ? MinimumWindowWidth : MinimumWindowWidthWithoutDetails;
            Size minimum = new Size(width + (vertical ? topStrip.Width : 0), MinimumWindowHeight);
            if (MinimumSize != minimum)
            {
                MinimumSize = minimum;
            }
        }

        private void Toolbar_EndDrag(object sender, EventArgs e)
        {
            ApplyToolbarDisplayMode();
            ToolStripPanel panel = topStrip.Parent as ToolStripPanel;
            if (panel == null || !GetToolbarPanels().Contains(panel))
            {
                return;
            }
            string dock = panel.Dock.ToString();
            int offset = Math.Max(0, panel.Orientation == Orientation.Vertical ? topStrip.Top : topStrip.Left);
            if (store.ToolbarDock != dock || store.ToolbarOffset != offset)
            {
                store.ToolbarDock = dock;
                store.ToolbarOffset = offset;
                SaveData();
            }
        }

        // Creates the context menus for moving lists and tasks.
        private void InitializeMoveMenus()
        {
            ToolStripMenuItem createList = CreateContextAction(TextId.CreateList, ActionGlyph.Plus, NewListButton_Click);
            ToolStripMenuItem renameList = CreateContextAction(TextId.RenameList, ActionGlyph.Pencil, RenameListButton_Click);
            ToolStripMenuItem deleteList = CreateContextAction(TextId.DeleteList, ActionGlyph.Cross, DeleteListButton_Click);
            ToolStripMenuItem createListTask = CreateContextAction(TextId.CreateTask, ActionGlyph.Plus, AddTaskButton_Click);
            ToolStripMenuItem editListTask = CreateContextAction(TextId.EditTask, ActionGlyph.Pencil, EditTaskButton_Click);
            ToolStripMenuItem deleteListTask = CreateContextAction(TextId.DeleteTask, ActionGlyph.Cross, DeleteTaskButton_Click);
            listMoveMenu.Items.AddRange(new ToolStripItem[]
            {
                createList, renameList, deleteList, new ToolStripSeparator(), createListTask, editListTask, deleteListTask,
                new ToolStripSeparator()
            });
            InitializeMoveMenu(listMoveMenu, listsListBox, offset => MoveList(CurrentList, offset));
            listMoveMenu.Opening += delegate
            {
                bool hasList = CurrentList != null;
                renameList.Enabled = deleteList.Enabled = createListTask.Enabled = hasList;
                TodoItem[] selected = tasksListBox.SelectedTasks();
                TaskListBox.SubtaskRow child = tasksListBox.SelectedSubtask;
                editListTask.Visible = hasList && (child != null || selected.Length == 1);
                deleteListTask.Visible = hasList && (child != null || selected.Length > 0);
                SetActionCaption(editListTask, child != null ? TextId.EditSubtask : TextId.EditTask, TextId.EditTask);
                SetActionCaption(deleteListTask, child != null ? TextId.DeleteSubtask :
                    selected.Length > 1 ? TextId.DeleteSelectedTasks : TextId.DeleteTask, TextId.DeleteTask);
            };

            ToolStripMenuItem createTask = CreateContextAction(TextId.CreateTask, ActionGlyph.Plus, AddTaskButton_Click);
            ToolStripMenuItem addSubtask = CreateMenuItem(TextId.AddSubtask, AddSubtaskButton_Click, false);
            addSubtask.Image = addSubtaskButton.Image;
            ToolStripMenuItem editTask = CreateContextAction(TextId.EditTask, ActionGlyph.Pencil, EditTaskButton_Click);
            ToolStripMenuItem deleteSelected = CreateContextAction(TextId.DeleteTask, ActionGlyph.Cross, DeleteTaskButton_Click);
            taskMoveMenu.Items.AddRange(new ToolStripItem[]
            {
                createTask, addSubtask, editTask, deleteSelected, new ToolStripSeparator()
            });
            InitializeMoveMenu(taskMoveMenu, tasksListBox, StepSelectedTasks);
            ToolStripMenuItem moveToList = new ToolStripMenuItem { Image = ListIconCatalog.GetImage("131.png") };
            ToolStripMenuItem markComplete = new ToolStripMenuItem { Image = ListIconCatalog.GetImage("152.png") };
            ToolStripMenuItem markIncomplete = new ToolStripMenuItem { Image = ListIconCatalog.GetImage("151.png") };
            ToolStripMenuItem selectAll = new ToolStripMenuItem { Image = ListIconCatalog.GetImage("186.png") };
            markComplete.Click += delegate { MarkSelectionComplete(true); };
            markIncomplete.Click += delegate { MarkSelectionComplete(false); };
            selectAll.Click += delegate { tasksListBox.SelectAllTasks(); };
            taskMoveMenu.Items.AddRange(new ToolStripItem[]
            {
                moveToList, new ToolStripSeparator(), markComplete, markIncomplete,
                new ToolStripSeparator(), selectAll
            });
            taskMoveMenu.Opening += delegate
            {
                TodoItem[] selected = tasksListBox.SelectedTasks();
                TaskListBox.SubtaskRow child = tasksListBox.SelectedSubtask;
                createTask.Enabled = store.Lists.Count > 0;
                addSubtask.Visible = selected.Length == 1 && tasksListBox.SelectedItems.Count == 1;
                editTask.Enabled = child != null || selected.Length == 1;
                SetActionCaption(editTask, child != null ? TextId.EditSubtask : TextId.EditTask, TextId.EditTask);
                markComplete.Text = L10n.Get(TextId.MarkTasksComplete);
                markComplete.Enabled = child != null ? !child.Subtask.IsComplete : selected.Any(item => !item.IsComplete);
                markIncomplete.Text = L10n.Get(TextId.MarkTasksIncomplete);
                markIncomplete.Enabled = child != null ? child.Subtask.IsComplete : selected.Any(item => item.IsComplete);
                TextId deleteCaption = selected.Length > 1 ? TextId.DeleteSelectedTasks : TextId.DeleteTask;
                SetActionCaption(deleteSelected, child != null ? TextId.DeleteSubtask : deleteCaption, TextId.DeleteTask);
                deleteSelected.Enabled = child != null || selected.Length > 0;
                selectAll.Text = L10n.Get(TextId.SelectAllTasks);
                selectAll.Enabled = tasksListBox.Items.OfType<TodoItem>().Count() > selected.Length;
                moveToList.Text = L10n.Get(TextId.MoveToList);
                while (moveToList.DropDownItems.Count > 0)
                {
                    moveToList.DropDownItems[0].Dispose();
                }

                foreach (TodoList list in store.Lists)
                {
                    if (!selected.Any(item => !list.Items.Contains(item)))
                    {
                        continue;
                    }

                    TodoList destination = list;
                    ToolStripMenuItem target = new ToolStripMenuItem(
                        (destination.Name ?? String.Empty).Replace("&", "&&"),
                        ListIconCatalog.GetImage(destination.IconKey));
                    target.Click += delegate { MoveTasksToList(tasksListBox.SelectedTasks(), destination); };
                    moveToList.DropDownItems.Add(target);
                }
                moveToList.Enabled = selected.Length > 0 && moveToList.DropDownItems.Count > 0;
            };
        }

        private ToolStripMenuItem CreateContextAction(TextId action, ActionGlyph glyph, EventHandler click)
        {
            ToolStripMenuItem item = CreateMenuItem(action, click, false);
            item.Image = ActionButton.GetGlyphImage(glyph);
            return item;
        }

        // Wires shared selection, movement, and context-menu behavior for a list box.
        private void InitializeMoveMenu(ContextMenuStrip menu, ListBox listBox, Action<int> move)
        {
            ToolStripMenuItem moveUp = new ToolStripMenuItem { Image = ListIconCatalog.GetImage("134.png") };
            ToolStripMenuItem moveDown = new ToolStripMenuItem { Image = ListIconCatalog.GetImage("133.png") };
            moveUp.Click += delegate { move(-1); };
            moveDown.Click += delegate { move(1); };
            menu.Items.Add(moveUp);
            menu.Items.Add(moveDown);
            menu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                moveUp.Text = L10n.Get(TextId.MoveUp);
                moveDown.Text = L10n.Get(TextId.MoveDown);
                if (listBox == tasksListBox)
                {
                    TodoItem[] selected = tasksListBox.SelectedTasks();
                    moveUp.Enabled = GetSteppedTaskOrder(selected, -1) != null;
                    moveDown.Enabled = GetSteppedTaskOrder(selected, 1) != null;
                }
                else
                {
                    int index = store.Lists.IndexOf(CurrentList);
                    moveUp.Enabled = index > 0;
                    moveDown.Enabled = index >= 0 && index < store.Lists.Count - 1;
                }
            };
            listBox.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Right)
                {
                    return;
                }

                int index = RowAtPoint(listBox, e.Location);
                if (index < 0)
                {
                    if (listBox == tasksListBox)
                    {
                        tasksListBox.SelectOnly(-1);
                    }
                    return;
                }

                if (listBox == tasksListBox)
                {
                    if (!tasksListBox.GetSelected(index) || tasksListBox.TaskAt(index) == null)
                    {
                        tasksListBox.SelectOnly(index);
                    }
                }
                else if (listBox.Items[index] is TodoList)
                {
                    listBox.SelectedIndex = index;
                }
            };
            listBox.ContextMenuStrip = menu;
        }

        // Updates the main window's captions and menus for the selected language.
        private void ApplyLanguage()
        {
            shortcuts = KeyboardShortcuts.Load(store);
            activeShortcuts.Clear();
            foreach (KeyValuePair<TextId, Keys> binding in shortcuts)
            {
                if (binding.Value != Keys.None)
                {
                    activeShortcuts.Add(binding.Value, shortcutCommands[binding.Key]);
                }
            }

            Text = L10n.Get(TextId.WindowTitle);
            trayOpenItem.Text = L10n.Get(TextId.OpenTaskinator);
            trayAddWidgetItem.Text = L10n.Get(TextId.AddWidget);
            trayExitItem.Text = L10n.Get(TextId.Exit);
            listColumnTitleLabel.Text = L10n.Get(TextId.Lists);
            listsListBox.AccessibleName = listColumnTitleLabel.Text;
            tasksListBox.AccessibleName = L10n.Get(TextId.Tasks);
            taskDetailsPanel.ApplyLanguage();
            detailsSplitter.AccessibleName = L10n.Get(TextId.TaskDetails);
            SetTaskDetailsButtonCaption();
            foreach (KeyValuePair<ToolStripItem, TextId> action in actionText)
            {
                SetActionCaption(action.Key, action.Value, action.Value);
            }
            UpdateToolbarDefaults();
            ApplyToolbarDisplayMode();
        }

        // Updates an action button's accessible caption and shortcut tooltip.
        private void SetActionCaption(ToolStripItem item, TextId captionId, TextId shortcutId)
        {
            string caption = L10n.Get(captionId);
            Keys shortcut;
            shortcuts.TryGetValue(shortcutId, out shortcut);
            if (shortcutId == TextId.HelpTopics)
            {
                shortcut = Keys.F1;
            }
            item.Text = caption;
            item.AccessibleName = caption;
            item.ToolTipText = KeyboardShortcuts.WithShortcut(caption, shortcut);
            ToolStripMenuItem menuItem = item as ToolStripMenuItem;
            if (menuItem != null)
            {
                menuItem.ShortcutKeyDisplayString = shortcut == Keys.None ? String.Empty : KeyboardShortcuts.Format(shortcut);
            }
        }

        // Executes a configured command when its shortcut is pressed.
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (taskDetailsPanel != null && taskDetailsPanel.EditorHasFocus && keyData != Keys.F1 &&
                keyData != shortcuts[TextId.CreateTask])
            {
                return base.ProcessCmdKey(ref msg, keyData);
            }
            Action command;
            if (keyData == Keys.F1)
            {
                command = OpenHelp;
            }
            else if (!activeShortcuts.TryGetValue(keyData, out command))
            {
                return base.ProcessCmdKey(ref msg, keyData);
            }

            const long keyWasDown = 1L << 30;
            if ((msg.LParam.ToInt64() & keyWasDown) == 0)
            {
                command();
            }
            return true;
        }

        // Applies the selected theme to the main window and its controls.
        private void ApplyTheme()
        {
            ThemeStyle theme = ThemeStyle.Current;
            ApplyStripTheme(topStrip, theme != null);
            ApplyStripTheme(mainMenu, theme != null);
            ApplyStripTheme(applicationMenu, theme != null);
            ApplyStripTheme(listMoveMenu, theme != null);
            ApplyStripTheme(taskMoveMenu, theme != null);
            mainMenu.ForeColor = theme == null ? SystemColors.MenuText : theme.Ink;
            foreach (ToolStripPanel panel in GetToolbarPanels())
            {
                panel.BackColor = theme == null ? SystemColors.Control : theme.Surface;
                if (theme == null)
                {
                    panel.RenderMode = ToolStripRenderMode.System;
                }
                else
                {
                    panel.Renderer = themeToolbarRenderer;
                }
            }
            toolbarContainer.ContentPanel.BackColor = theme == null ? SystemColors.Control : theme.Surface;
            ThemeStyle.ApplyTo(this);
        }

        // Keeps menus opened from the toolbar and the main window in the same color scheme.
        private void ApplyStripTheme(ToolStrip strip, bool themed)
        {
            if (themed)
            {
                strip.Renderer = themeToolbarRenderer;
            }
            else
            {
                strip.RenderMode = ToolStripRenderMode.System;
            }
            foreach (ToolStripDropDownItem item in strip.Items.OfType<ToolStripDropDownItem>())
            {
                if (item.HasDropDownItems)
                {
                    ApplyStripTheme(item.DropDown, themed);
                }
            }
        }

        // Refreshes themed controls when Windows system colors change.
        protected override void OnSystemColorsChanged(EventArgs e)
        {
            base.OnSystemColorsChanged(e);
            if (toolbarContainer != null)
            {
                ApplyTheme();
            }
        }

        // Creates a label for a section heading.
        private static Label CreateSectionTitle()
        {
            Label label = new Label();
            label.AutoEllipsis = true;
            label.BackColor = Color.Transparent;
            label.Dock = DockStyle.Fill;
            label.Font = new Font("Tahoma", 9F, FontStyle.Bold);
            label.Padding = new Padding(8, 0, 0, 0);
            label.TextAlign = ContentAlignment.MiddleLeft;
            return label;
        }

        // Creates a compact toolbar button with a menu for list and task commands.
        private ToolStripSplitButton CreateToolbarMenu(ActionGlyph glyph, TextId caption, params ToolStripItem[] items)
        {
            var button = new ContextActionSplitButton
            {
                DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
                TextAlign = ContentAlignment.MiddleLeft,
                ImageAlign = ContentAlignment.MiddleLeft,
                Image = ActionButton.GetGlyphImage(glyph),
                AutoToolTip = false
            };
            button.DropDownItems.AddRange(items);
            actionText.Add(button, caption);
            return button;
        }

        private void SetToolbarTarget(bool tasks)
        {
            if (toolbarTargetsTasks == tasks)
            {
                return;
            }
            toolbarTargetsTasks = tasks;
            UpdateToolbarDefaults();
        }

        // The primary button follows the last active pane; the arrow always offers both commands.
        private void UpdateToolbarDefaults()
        {
            SetToolbarDefault(createMenuButton, toolbarTargetsTasks ? addTaskMenuItem : createListMenuItem);
            SetToolbarDefault(editMenuButton, toolbarTargetsTasks ? editTaskMenuItem : renameListMenuItem);
            SetToolbarDefault(deleteMenuButton, toolbarTargetsTasks ? deleteTaskMenuItem : deleteListMenuItem);
        }

        private static void SetToolbarDefault(ToolStripSplitButton button, ToolStripMenuItem preferred)
        {
            button.DefaultItem = preferred.Enabled ? preferred : null;
            button.Text = preferred.Text;
            button.AccessibleName = preferred.AccessibleName;
            button.ToolTipText = preferred.ToolTipText;
        }

        // Registers each menu command with its existing keyboard shortcut.
        private ToolStripMenuItem CreateMenuItem(TextId action, EventHandler click, bool registerShortcut = true)
        {
            var item = new ToolStripMenuItem();
            item.Click += click;
            actionText.Add(item, action);
            if (registerShortcut)
            {
                shortcutCommands.Add(action, delegate
                {
                    if (item.Enabled)
                    {
                        click(item, EventArgs.Empty);
                    }
                });
            }
            return item;
        }

        // Runs the UI with the startup visibility appropriate to the launch mode.
        internal void Run(bool automaticStartup)
        {
            bool startHidden = automaticStartup && !store.ShowWindowOnStartup;
            if (startHidden && !IsHandleCreated)
            {
                // A manual launch uses the window handle to activate this instance.
                CreateHandle();
            }

            trayIcon.Visible = true;
            reminderTimer.Start();
            RestoreWidgets();
            if (!startHidden)
            {
                Application.Run(this);
                return;
            }

            FormClosed += delegate { Application.ExitThread(); };
            Application.Run();
        }

        // Sets the split-pane limits once the window has its final initial size.
        private void MainForm_Shown(object sender, EventArgs e)
        {
            // SplitContainer получает фактический размер только после показа формы.
            // Поэтому ограничения задаются здесь, а не в InitializeComponent.
            mainSplit.Panel1MinSize = ListColumnMinimumWidth;
            UpdateTaskPaneMinimumWidth();
            int maximumDistance = mainSplit.ClientSize.Width - mainSplit.Panel2MinSize - mainSplit.SplitterWidth;
            mainSplit.SplitterDistance = Math.Min(maximumDistance, Math.Max(ListColumnMinimumWidth, store.ListColumnWidth));
            ApplyTaskDetailsWidth();
            windowLayoutRestored = true;
            mainSplit.SplitterMoved += delegate
            {
                if (Visible && WindowState != FormWindowState.Minimized)
                {
                    store.ListColumnWidth = mainSplit.SplitterDistance;
                    ScheduleDetailsPreferencesSave();
                }
            };
            RememberWindowSize();
        }

        // Keeps a saved normal size within the available desktop and current minimum size.
        private void RestoreWindowSize()
        {
            Size available = Screen.PrimaryScreen.WorkingArea.Size;
            Size = new Size(
                Math.Max(MinimumSize.Width, Math.Min(available.Width, store.WindowWidth)),
                Math.Max(MinimumSize.Height, Math.Min(available.Height, store.WindowHeight)));
            if (store.WindowMaximized)
            {
                WindowState = FormWindowState.Maximized;
            }
        }

        private void RememberWindowSize()
        {
            if (!windowLayoutRestored || !Visible || WindowState == FormWindowState.Minimized)
            {
                return;
            }

            Size normalSize = WindowState == FormWindowState.Normal ? Size : RestoreBounds.Size;
            if (normalSize.Width > 0 && normalSize.Height > 0)
            {
                store.WindowWidth = normalSize.Width;
                store.WindowHeight = normalSize.Height;
            }
            store.WindowMaximized = WindowState == FormWindowState.Maximized;
        }

        private void UpdateTaskPaneMinimumWidth()
        {
            int minimum = TaskListMinimumWidth;
            if (store.ShowTaskDetails)
            {
                minimum += TaskDetailsMinimumWidth + detailsSplitter.Width;
            }
            int maximumDistance = mainSplit.ClientSize.Width - minimum - mainSplit.SplitterWidth;
            if (mainSplit.SplitterDistance > maximumDistance)
            {
                mainSplit.SplitterDistance = Math.Max(mainSplit.Panel1MinSize, maximumDistance);
            }
            mainSplit.Panel2MinSize = minimum;
        }

        // Creates the tray menu and attaches actions to the notification icon.
        private void InitializeTray()
        {
            using (Icon menuIcon = new Icon(applicationIcon, trayMenu.ImageScalingSize))
            {
                trayOpenImage = menuIcon.ToBitmap();
            }
            trayOpenItem = new ToolStripMenuItem { Image = trayOpenImage };
            trayOpenItem.Click += ShowMainWindow_Click;
            trayExitItem = new ToolStripMenuItem { Image = ListIconCatalog.GetImage("door-open-out.png") };
            trayExitItem.Click += ExitFromTray_Click;
            trayMenu.Items.Add(trayOpenItem);
            InitializeWidgetMenu();
            trayMenu.Items.Add(trayExitItem);
            trayIcon.Icon = Icon;
            trayIcon.Text = Program.AppName;
            trayIcon.ContextMenuStrip = trayMenu;
            trayIcon.DoubleClick += ShowMainWindow_Click;
            trayIcon.BalloonTipClicked += ShowMainWindow_Click;
            reminderTimer.Interval = 1000;
            reminderTimer.Tick += ReminderTimer_Tick;
        }

        // Opens the main window from the tray menu.
        private void ShowMainWindow_Click(object sender, EventArgs e)
        {
            ShowMainWindow();
        }

        // Shows, restores, and activates the main window.
        private void ShowMainWindow()
        {
            if (exitRequested)
            {
                return;
            }
            Show();
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            Activate();
        }

        // Requests application exit from the tray menu.
        private void ExitFromTray_Click(object sender, EventArgs e)
        {
            exitRequested = true;
            Close();
        }

        // Starts tracking toolbar positions during interactive resizing.
        protected override void OnResizeBegin(EventArgs e)
        {
            if (LegacyWindowPainting && topStrip != null)
            {
                toolbarBounds = topStrip.Bounds;
                inSizeMove = true;
                // Use the shared buffer for the outer window resize. Native splitters and
                // scrollbars need to draw their live feedback directly during client-area drags.
                UpdateStyles();
            }
            base.OnResizeBegin(e);
        }

        // Queues the moved action strips for the same paint pass as the rest of the window.
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            RememberWindowSize();
            if (inSizeMove && topStrip.Bounds != toolbarBounds)
            {
                toolbarBounds = topStrip.Bounds;
                topStrip.Invalidate(true);
            }
        }

        // Stops tracking toolbar positions when interactive resizing ends.
        protected override void OnResizeEnd(EventArgs e)
        {
            if (inSizeMove)
            {
                inSizeMove = false;
                UpdateStyles();
                Invalidate(true);
            }
            else if (ThemeStyle.Current != null)
            {
                Invalidate(true);
            }
            base.OnResizeEnd(e);
        }

        // Handles the message that activates this instance from a subsequent launch.
        protected override void WndProc(ref Message m)
        {
            if (m.Msg != 0 && m.Msg == Program.ShowWindowMessage && store != null)
            {
                ShowMainWindow();
                return;
            }
            base.WndProc(ref m);
        }

        private TodoList CurrentList
        {
            get { return listsListBox.SelectedItem as TodoList; }
        }

        private TodoItem CurrentItem
        {
            get
            {
                TodoItem[] selected = tasksListBox.SelectedTasks();
                return selected.Length == 1 ? selected[0] : null;
            }
        }

        // Rebuilds the list selector and restores the requested list or built-in view.
        private void LoadLists(string selectedListId, MetaList selectedMetaList = null)
        {
            loadingLists = true;
            listsListBox.BeginUpdate();
            try
            {
                listsListBox.Items.Clear();
                listsListBox.Items.Add(new ListGroupTitle(TextId.Overview));
                listsListBox.Items.AddRange(MetaLists);
                listsListBox.Items.Add(new ListGroupTitle(TextId.MyLists));
                foreach (TodoList list in store.Lists)
                {
                    listsListBox.Items.Add(list);
                }

                TodoList selectedList = store.Lists.Find(list => list.Id == selectedListId) ?? store.Lists.FirstOrDefault();
                listsListBox.SelectedItem = (object)selectedMetaList ?? (object)selectedList ?? MetaLists[0];
            }
            finally
            {
                listsListBox.EndUpdate();
                loadingLists = false;
            }
            LoadTasks();
        }

        // Rebuilds the task rows for the selected list or built-in view.
        private void LoadTasks()
        {
            tasksListBox.BeginUpdate();
            tasksListBox.Items.Clear();
            tasksListBox.ShowDescriptions = store.ShowTaskDescriptions;
            tasksListBox.ShowSubtaskProgress = store.ShowTaskSubtaskProgress;
            tasksListBox.ShowTags = store.ShowTaskTags;
            tasksListBox.ShowReminders = store.ShowTaskReminders;
            tasksListBox.ShowSources = store.ShowTaskSources;
            tasksListBox.SetTags(store.Tags);
            TodoList list = CurrentList;
            MetaList metaList = CurrentMetaList;
            tasksListBox.SetTaskSources(metaList == null ? Enumerable.Empty<TodoList>() : store.Lists);
            taskViewDate = DateTime.Today;

            bool hasCompletedTasks = false;
            if (metaList != null)
            {
                listTitleLabel.Text = metaList.ToString();
                foreach (TodoItem task in GetMetaTasks(store.Lists, metaList.Caption, taskViewDate))
                {
                    AddTaskRows(task);
                }
            }
            else if (list != null)
            {
                listTitleLabel.Text = list.Name;
                List<TodoItem> completed = new List<TodoItem>();
                foreach (TodoItem item in list.Items)
                {
                    if (item.IsComplete)
                    {
                        completed.Add(item);
                    }
                    else
                    {
                        AddTaskRows(item);
                    }
                }

                hasCompletedTasks = completed.Count > 0;
                if (hasCompletedTasks)
                {
                    bool expanded = expandedCompletedLists.Contains(list.Id);
                    tasksListBox.Items.Add(new TaskListBox.CompletedTasksHeader(completed, store.ShowSeparateSubtaskCount, expanded));
                    if (expanded)
                    {
                        foreach (TodoItem item in completed)
                        {
                            AddTaskRows(item);
                        }
                    }
                }
            }
            else
            {
                listTitleLabel.Text = L10n.Get(TextId.SelectOrCreateList);
            }
            tasksListBox.EndUpdate();
            listsListBox.Invalidate();
            deleteCompletedTasksButton.Enabled = hasCompletedTasks;
            UpdateTaskControls();
        }

        // Adds a task row and its expanded subtask rows.
        private void AddTaskRows(TodoItem task)
        {
            tasksListBox.Items.Add(task);
            if (tasksWithExpandedSubtasks.Contains(task.Id))
            {
                foreach (TodoSubtask subtask in task.Subtasks)
                {
                    tasksListBox.Items.Add(new TaskListBox.SubtaskRow(task, subtask));
                }
            }
        }

        // Updates which subtasks are visible and refreshes the affected rows.
        private void TasksListBox_SubtasksToggled(TodoItem task)
        {
            int row = tasksListBox.Items.IndexOf(task);
            if (row < 0)
            {
                return;
            }
            bool expanded = tasksWithExpandedSubtasks.Add(task.Id);
            if (!expanded)
            {
                tasksWithExpandedSubtasks.Remove(task.Id);
            }
            tasksListBox.SetSubtaskRows(row, task, expanded);
        }

        // Expands or collapses the completed section in the current view.
        private void TasksListBox_CompletedSectionToggled(object sender, EventArgs e)
        {
            string listId = CurrentList.Id;
            if (!expandedCompletedLists.Remove(listId))
            {
                expandedCompletedLists.Add(listId);
            }

            int headerIndex = tasksListBox.SelectedIndex;
            int topIndex = tasksListBox.TopIndex;
            LoadTasks();
            tasksListBox.SelectedIndex = headerIndex;
            tasksListBox.TopIndex = Math.Min(topIndex, headerIndex);
        }

        // Enables task actions according to the current view and selection.
        private void UpdateTaskControls()
        {
            bool hasList = CurrentList != null;
            TodoItem[] selected = tasksListBox.SelectedTasks();
            int selectedCount = selected.Length;
            TaskListBox.SubtaskRow subtask = tasksListBox.SelectedSubtask;
            bool subtaskSelected = subtask != null;
            bool canEditTask = subtaskSelected || selectedCount == 1;
            bool canDeleteTask = subtaskSelected || selectedCount > 0;
            addSubtaskButton.Available = selectedCount == 1 && tasksListBox.SelectedItems.Count == 1;
            editMenuButton.Enabled = hasList || canEditTask;
            deleteMenuButton.Enabled = hasList || canDeleteTask;
            renameListMenuItem.Enabled = deleteListMenuItem.Enabled = hasList;
            addTaskMenuItem.Enabled = store.Lists.Count > 0;
            editTaskMenuItem.Enabled = canEditTask;
            deleteTaskMenuItem.Enabled = canDeleteTask;
            SetActionCaption(editTaskMenuItem, subtaskSelected ? TextId.EditSubtask : TextId.EditTask, TextId.EditTask);
            SetActionCaption(deleteTaskMenuItem, subtaskSelected ? TextId.DeleteSubtask : TextId.DeleteTask, TextId.DeleteTask);
            UpdateToolbarDefaults();
            UpdateTaskDetails(selected, subtask);
        }

        private void UpdateTaskDetails(TodoItem[] selected, TaskListBox.SubtaskRow subtask)
        {
            TodoItem task = subtask != null ? subtask.Parent : selected.Length == 1 ? selected[0] : null;
            TodoSubtask selectedSubtask = subtask == null ? null : subtask.Subtask;
            TodoItem editingTask = taskDetailsPanel.EditingTask;
            TodoSubtask editingSubtask = taskDetailsPanel.EditingSubtask;
            if (editingTask != null && (!store.Lists.Any(source => source.Items.Contains(editingTask)) ||
                (editingSubtask != null && !editingTask.Subtasks.Contains(editingSubtask))))
            {
                taskDetailsPanel.EndEdit();
            }
            else if (editingTask != null && (editingTask != task || editingSubtask != selectedSubtask) &&
                !detailsSelectionChangeQueued && !finishingPanelEdit && IsHandleCreated)
            {
                // Wait until list rebuilds have restored the final selection.
                detailsSelectionChangeQueued = true;
                BeginInvoke((MethodInvoker)FinishPanelEditOnSelectionChange);
            }
            if (!store.ShowTaskDetails)
            {
                return;
            }
            TodoList list = task == null ? null : CurrentList ?? store.Lists.Find(source => source.Items.Contains(task));
            taskDetailsPanel.ShowSelection(task, list, selectedSubtask, store.Tags, selected.Length);
        }

        private void FinishPanelEditOnSelectionChange()
        {
            detailsSelectionChangeQueued = false;
            if (IsDisposed || Disposing || finishingPanelEdit || taskDetailsPanel.EditingTask == null)
            {
                return;
            }

            TodoItem editingTask = taskDetailsPanel.EditingTask;
            TodoSubtask editingSubtask = taskDetailsPanel.EditingSubtask;
            TaskListBox.SubtaskRow child = tasksListBox.SelectedSubtask;
            TodoItem selectedTask = child == null ? CurrentItem : child.Parent;
            TodoSubtask selectedSubtask = child == null ? null : child.Subtask;
            if (editingTask == selectedTask && editingSubtask == selectedSubtask)
            {
                return;
            }

            if (!TryFinishPanelEdit(false))
            {
                // Keep the draft and restore its selection if validation or saving fails.
                TodoList list = store.Lists.Find(source => source.Items.Contains(editingTask));
                if (list != null && !tasksListBox.Items.Contains(editingTask))
                {
                    listsListBox.SelectedItem = list;
                }
                SelectTask(editingTask, editingSubtask);
                SetTaskDetailsVisibility(true);
            }
        }

        private void SetTaskDetailsVisibility(bool visible)
        {
            if (!visible && detailsColumn.ContainsFocus)
            {
                tasksListBox.Focus();
            }
            store.ShowTaskDetails = visible;
            UpdateToolbarMinimumWindowSize();
            UpdateTaskPaneMinimumWidth();
            if (visible)
            {
                ApplyTaskDetailsWidth();
            }
            detailsColumn.Visible = visible;
            detailsSplitter.Visible = visible;
            taskDetailsButton.Checked = visible;
            SetTaskDetailsButtonCaption();
            if (visible)
            {
                UpdateTaskDetails(tasksListBox.SelectedTasks(), tasksListBox.SelectedSubtask);
            }
            ScheduleDetailsPreferencesSave();
        }

        private void ApplyTaskDetailsWidth()
        {
            int available = mainSplit.Panel2.ClientSize.Width - detailsSplitter.Width - TaskListMinimumWidth;
            if (available >= TaskDetailsMinimumWidth)
            {
                detailsColumn.Width = Math.Min(available, Math.Max(TaskDetailsMinimumWidth, store.TaskDetailsWidth));
            }
        }

        private void TaskDetailsSplitter_Moved(object sender, SplitterEventArgs e)
        {
            if (detailsColumn.Width != store.TaskDetailsWidth)
            {
                store.TaskDetailsWidth = detailsColumn.Width;
                ScheduleDetailsPreferencesSave();
            }
        }

        private void ScheduleDetailsPreferencesSave()
        {
            detailsPreferencesTimer.Stop();
            detailsPreferencesTimer.Start();
        }

        private void PaintTaskDetailsSplitter(object sender, PaintEventArgs e)
        {
            ThemeStyle theme = ThemeStyle.Current;
            if (theme != null)
            {
                theme.PaintWorkspace(e.Graphics, detailsSplitter, detailsSplitter.ClientRectangle);
            }
            using (var brush = new SolidBrush(theme == null ? SystemColors.ControlDark : theme.Border))
            {
                int x = (detailsSplitter.Width - 2) / 2;
                int y = detailsSplitter.Height / 2 - 5;
                for (int i = 0; i < 3; i++)
                {
                    e.Graphics.FillRectangle(brush, x, y + 4 * i, 2, 2);
                }
            }
        }

        private void SetTaskDetailsButtonCaption()
        {
            taskDetailsButton.Text = L10n.Get(TextId.TaskDetails);
            taskDetailsButton.AccessibleName = taskDetailsButton.Text;
            taskDetailsButton.ToolTipText = L10n.Get(store.ShowTaskDetails ? TextId.CloseTaskDetails : TextId.ShowTaskDetails);
        }

        private void SavePanelTask(TodoItem item, TaskEditorForm editor)
        {
            TodoItem[] selected = tasksListBox.SelectedTasks();
            TaskListBox.SubtaskRow selectedSubtask = tasksListBox.SelectedSubtask;
            int subtaskIndex = selectedSubtask != null && selectedSubtask.Parent == item
                ? editor.IndexOfSubtask(selectedSubtask.Subtask) : -1;
            int top = tasksListBox.TopIndex;
            TodoItem updated = SaveTaskEditor(item, editor);
            if (updated == null)
            {
                return;
            }

            taskDetailsPanel.EndEdit();
            if (selectedSubtask != null && selectedSubtask.Parent != item)
            {
                ReloadSubtaskSelection(selectedSubtask.Parent, selectedSubtask.Parent.Subtasks.IndexOf(selectedSubtask.Subtask));
                return;
            }
            LoadTasks();
            if (selectedSubtask != null || (selected.Length == 1 && selected[0] == item))
            {
                SelectTask(updated, subtaskIndex >= 0 ? updated.Subtasks[subtaskIndex] : null);
            }
            else
            {
                RestoreTaskSelection(Array.ConvertAll(selected, task => task == item ? updated : task), top);
            }
        }

        private bool SavePanelSubtask(TodoSubtask subtask, string title, string description)
        {
            string previousTitle = subtask.Title;
            string previousDescription = subtask.Description;
            if (title == previousTitle && description == (previousDescription ?? String.Empty))
            {
                return true;
            }
            subtask.Title = title;
            subtask.Description = description;
            if (!TrySaveData(store, delegate
            {
                subtask.Title = previousTitle;
                subtask.Description = previousDescription;
            }))
            {
                return false;
            }
            TaskListBox.SubtaskRow selectedSubtask = tasksListBox.SelectedSubtask;
            if (selectedSubtask != null)
            {
                ReloadSubtaskSelection(selectedSubtask.Parent, selectedSubtask.Parent.Subtasks.IndexOf(selectedSubtask.Subtask));
            }
            else
            {
                TodoItem[] selected = tasksListBox.SelectedTasks();
                int top = tasksListBox.TopIndex;
                LoadTasks();
                RestoreTaskSelection(selected, top);
            }
            return true;
        }

        // Loads the tasks for the newly selected list or view.
        private void ListsListBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!loadingLists)
            {
                LoadTasks();
            }
        }

        // Draws the list row with its icon, caption, and selection state.
        private void ListsListBox_DrawItem(object sender, DrawItemEventArgs e)
        {
            ThemeStyle theme = ThemeStyle.Current;
            if (e.Index < 0 || e.Index >= listsListBox.Items.Count)
            {
                e.DrawBackground();
                return;
            }

            object row = listsListBox.Items[e.Index];
            const TextFormatFlags textFlags = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
            if (row is ListGroupTitle)
            {
                e.Graphics.FillRectangle(SystemBrushes.Window, e.Bounds);
                Rectangle titleBounds = Rectangle.FromLTRB(e.Bounds.Left + 8, e.Bounds.Top, e.Bounds.Right, e.Bounds.Bottom);
                TextRenderer.DrawText(e.Graphics, row.ToString(), listColumnTitleLabel.Font, titleBounds, e.ForeColor,
                    textFlags | TextFormatFlags.EndEllipsis);
                ThemeStyle.PaintBottomBorder(e.Graphics, e.Bounds, theme == null ? SystemColors.ControlDark : theme.Border);
                return;
            }

            bool selected = (e.State & DrawItemState.Selected) != 0;
            bool themedSelection = selected && theme != null;
            if (themedSelection)
            {
                ThemeStyle.PaintSelection(e.Graphics, e.Bounds);
            }
            else
            {
                e.DrawBackground();
            }
            TodoList list = row as TodoList;
            Color textColor = themedSelection ? theme.Ink : e.ForeColor;

            Rectangle iconBounds = new Rectangle(e.Bounds.Left + 4, e.Bounds.Top + 4, 16, 16);
            Image image = ListIconCatalog.GetImage(list == null ? ((MetaList)row).IconKey : list.IconKey);
            if (image.Size == iconBounds.Size)
            {
                e.Graphics.DrawImageUnscaled(image, iconBounds.Location);
            }
            else
            {
                e.Graphics.DrawImage(image, iconBounds);
            }

            int nameRight = e.Bounds.Right - 4;
            string count = list == null ? TodoList.FormatCount(GetMetaTasks(store.Lists, ((MetaList)row).Caption, taskViewDate).Count(), 0, false)
                : list.GetCountText(store.CountOnlyIncompleteTasks, store.ShowSeparateSubtaskCount);
            if (count.Length > 0)
            {
                Color countColor = SystemInformation.HighContrast || (selected && !themedSelection)
                    ? textColor : Color.FromArgb(96, 96, 96);
                int countWidth = TextRenderer.MeasureText(e.Graphics, count, e.Font, e.Bounds.Size, textFlags).Width;
                Rectangle countBounds = new Rectangle(nameRight - countWidth, e.Bounds.Top, countWidth, e.Bounds.Height);
                TextRenderer.DrawText(e.Graphics, count, e.Font, countBounds, countColor, textFlags | TextFormatFlags.Right);
                nameRight = countBounds.Left - 6;
            }

            Rectangle nameBounds = Rectangle.FromLTRB(e.Bounds.Left + 27, e.Bounds.Top, nameRight, e.Bounds.Bottom);
            if (nameBounds.Width > 0)
            {
                TextRenderer.DrawText(e.Graphics, row.ToString() ?? String.Empty, e.Font, nameBounds, textColor,
                    textFlags | TextFormatFlags.EndEllipsis);
            }
            ThemeStyle.DrawRowFocus(e, themedSelection, textColor);
        }

        // Prompts for a list name and icon, then saves the new list.
        private void NewListButton_Click(object sender, EventArgs e)
        {
            using (TextPromptForm dialog = new TextPromptForm(L10n.Get(TextId.NewList), L10n.Get(TextId.ListName), String.Empty, ListIconCatalog.DefaultIconKey))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                TodoList list = new TodoList();
                list.Name = dialog.Value;
                list.IconKey = dialog.IconKey;
                store.Lists.Add(list);
                SaveData();
                LoadLists(list.Id);
            }
        }

        // Opens task search and navigates to the result chosen by the user.
        private void SearchButton_Click(object sender, EventArgs e)
        {
            using (TaskSearchForm dialog = new TaskSearchForm(store))
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    var result = dialog.SelectedResult;
                    listsListBox.SelectedItem = result.List;
                    SelectTask(result.Task, result.Subtask);
                    tasksListBox.Focus();
                }
            }
        }

        // Shows the application information in the Windows About dialog.
        private void ShowAbout()
        {
            // Windows XP requires a writable buffer when the caption and heading are separated by #.
            StringBuilder title = new StringBuilder(L10n.Get(TextId.About) + "#" + L10n.Get(TextId.AboutTitle) + " (" + Program.AppVersion + ")");
            ShellAboutW(Handle, title, L10n.Get(TextId.AboutCredits), applicationIcon.Handle);
        }

        // Opens the help file for the active language.
        private void OpenHelp()
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "help", L10n.LanguageCode, "Taskinator.chm");
            if (!File.Exists(path))
            {
                MessageBox.Show(this, L10n.Get(TextId.HelpFileMissing) + "\r\n\r\n" + path, L10n.Get(TextId.Help),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            Help.ShowHelp(this, path, HelpNavigator.TableOfContents);
        }

        // Opens settings and applies the saved changes to the main window.
        private void SettingsMenuButton_Click(object sender, EventArgs e)
        {
            TodoList selectedList = CurrentList;
            MetaList selectedMetaList = CurrentMetaList;
            TodoItem selectedTask = CurrentItem;
            using (SettingsForm dialog = new SettingsForm(store))
            {
                while (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    TodoStore proposed = dialog.GetStore();
                    proposed.RemoveMissingTags();
                    bool startupChanged = proposed.StartWithWindows != store.StartWithWindows;
                    if (startupChanged && !UpdateWindowsStartup(proposed.StartWithWindows, true))
                    {
                        continue;
                    }

                    if (!TrySaveData(proposed, delegate
                    {
                        if (startupChanged)
                        {
                            UpdateWindowsStartup(store.StartWithWindows, true);
                        }
                    }))
                    {
                        continue;
                    }

                    store = proposed;
                    L10n.SetLanguage(store.Language);
                    ApplyLanguage();
                    ThemeStyle.Select(store.Theme);
                    ApplyTheme();
                    LoadLists(selectedList == null ? null : selectedList.Id, selectedMetaList);
                    if (selectedTask != null)
                    {
                        SelectTask(store.Lists.SelectMany(list => list.Items).FirstOrDefault(item => item.Id == selectedTask.Id));
                    }
                    return;
                }
            }
        }

        // Updates the Windows startup registration and optionally displays an error.
        private bool UpdateWindowsStartup(bool enabled, bool showError)
        {
            string error;
            if (WindowsStartup.TrySetEnabled(enabled, out error))
            {
                return true;
            }

            Trace.TraceWarning("Could not update Taskinator startup registration: {0}", error);
            if (showError)
            {
                MessageBox.Show(this, L10n.Get(TextId.StartupChangeFailed) + "\r\n\r\n" + error,
                    L10n.Get(TextId.Settings), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            return false;
        }

        // Prompts for a new name and icon for the selected list.
        private void RenameListButton_Click(object sender, EventArgs e)
        {
            TodoList list = CurrentList;
            if (list == null)
            {
                return;
            }

            using (TextPromptForm dialog = new TextPromptForm(L10n.Get(TextId.RenameList), L10n.Get(TextId.ListName), list.Name, list.IconKey))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                list.Name = dialog.Value;
                list.IconKey = dialog.IconKey;
                SaveData();
                LoadLists(list.Id);
            }
        }

        // Confirms and deletes the selected list and its tasks.
        private void DeleteListButton_Click(object sender, EventArgs e)
        {
            TodoList list = CurrentList;
            if (list == null)
            {
                return;
            }

            DialogResult answer = MessageBox.Show(
                this,
                L10n.Format(TextId.ConfirmDeleteList, list.Name),
                Program.AppName,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes)
            {
                return;
            }

            int index = store.Lists.IndexOf(list);
            store.Lists.Remove(list);
            expandedCompletedLists.Remove(list.Id);
            RemoveWidgetsForList(list.Id);
            SaveData();
            string nextListId = null;
            if (store.Lists.Count > 0)
            {
                nextListId = store.Lists[Math.Min(index, store.Lists.Count - 1)].Id;
            }
            LoadLists(nextListId);
        }

        // Moves a regular list by an offset in the saved list order.
        private void MoveList(TodoList list, int offset)
        {
            TodoItem[] selected = list == CurrentList ? tasksListBox.SelectedTasks() : new TodoItem[0];
            int index = store.Lists.IndexOf(list);
            if (TryMove(store.Lists, index, store.Lists, index + offset))
            {
                LoadLists(list.Id);
                RestoreTaskSelection(selected);
            }
        }

        // Computes a one-step move for selected task blocks within their completion sections.
        private List<TodoItem> GetSteppedTaskOrder(TodoItem[] tasks, int offset)
        {
            TodoList list = CurrentList;
            if (tasks.Length == 0 || list == null)
            {
                return null;
            }

            HashSet<TodoItem> selected = new HashSet<TodoItem>(tasks);
            List<TodoItem> order = new List<TodoItem>(list.Items);
            int previousOpen = -1;
            int previousComplete = -1;
            bool moved = false;
            // Walk from the leading edge so each selected block advances by one row in its section.
            for (int i = offset < 0 ? 0 : order.Count - 1; i >= 0 && i < order.Count; i -= offset)
            {
                TodoItem task = order[i];
                int previous = task.IsComplete ? previousComplete : previousOpen;
                if (previous >= 0 && selected.Contains(task) && !selected.Contains(order[previous]))
                {
                    order[i] = order[previous];
                    order[previous] = task;
                    moved = true;
                }
                if (task.IsComplete)
                {
                    previousComplete = i;
                }
                else
                {
                    previousOpen = i;
                }
            }
            return moved ? order : null;
        }

        // Moves the selected tasks one row in the requested direction.
        private void StepSelectedTasks(int offset)
        {
            TodoItem[] selected = tasksListBox.SelectedTasks();
            SaveTaskOrder(GetSteppedTaskOrder(selected, offset), selected);
        }

        // Saves the new task order and restores the selection after refreshing the view.
        private void SaveTaskOrder(List<TodoItem> order, TodoItem[] selected)
        {
            if (order == null)
            {
                return;
            }

            TodoList list = CurrentList;
            int top = tasksListBox.TopIndex;
            List<TodoItem> previous = list.Items;
            list.Items = order;
            if (TrySaveData(store, delegate { list.Items = previous; }))
            {
                LoadTasks();
                RestoreTaskSelection(selected, top);
            }
        }

        // Moves selected tasks to another list and updates the visible selection.
        private void MoveTasksToList(TodoItem[] tasks, TodoList destination)
        {
            if (!store.Lists.Contains(destination) || !ChangeTaskLists(tasks, destination))
            {
                return;
            }

            if (CurrentMetaList != null)
            {
                int top = tasksListBox.TopIndex;
                LoadTasks();
                RestoreTaskSelection(tasks, top);
                return;
            }

            if (tasks.Any(task => task.IsComplete))
            {
                expandedCompletedLists.Add(destination.Id);
            }
            listsListBox.SelectedItem = destination;
            RestoreTaskSelection(tasks);
        }

        // Removes tasks from their source lists, optionally appends them to a destination, and rolls back on save failure.
        private bool ChangeTaskLists(TodoItem[] tasks, TodoList destination = null)
        {
            if (tasks.Length == 0)
            {
                return false;
            }

            HashSet<TodoItem> selected = new HashSet<TodoItem>(tasks);
            Dictionary<TodoList, List<TodoItem>> previousItems = new Dictionary<TodoList, List<TodoItem>>();
            List<TodoItem> moved = new List<TodoItem>();
            TodoList currentList = CurrentList;
            IEnumerable<TodoList> sources = currentList == null ? (IEnumerable<TodoList>)store.Lists : new[] { currentList };
            foreach (TodoList list in sources)
            {
                if (list == destination)
                {
                    continue;
                }

                List<TodoItem> remaining = list.Items.FindAll(item => !selected.Contains(item));
                if (remaining.Count < list.Items.Count)
                {
                    previousItems.Add(list, list.Items);
                    if (destination != null)
                    {
                        moved.AddRange(list.Items.Where(selected.Contains));
                    }
                    list.Items = remaining;
                }
            }
            if (previousItems.Count == 0)
            {
                return false;
            }
            if (destination != null)
            {
                previousItems.Add(destination, destination.Items);
                destination.Items = new List<TodoItem>(destination.Items);
                destination.Items.AddRange(moved);
            }
            return TrySaveData(store, delegate
            {
                foreach (KeyValuePair<TodoList, List<TodoItem>> previous in previousItems)
                {
                    previous.Key.Items = previous.Value;
                }
            });
        }

        // Moves an item by index after checking the source and destination positions.
        private bool TryMove<T>(List<T> source, int index, List<T> destination, int newIndex)
        {
            int destinationCount = source == destination ? source.Count - 1 : destination.Count;
            if (index < 0 || index >= source.Count || newIndex < 0 || newIndex > destinationCount ||
                (source == destination && index == newIndex))
            {
                return false;
            }

            T item = source[index];
            source.RemoveAt(index);
            destination.Insert(newIndex, item);
            return TrySaveData(store, delegate
            {
                destination.RemoveAt(newIndex);
                source.Insert(index, item);
            });
        }

        // Creates a default task and opens its editor in the details panel.
        private void AddTaskButton_Click(object sender, EventArgs e)
        {
            if (store.Lists.Count == 0)
            {
                MessageBox.Show(this, L10n.Get(TextId.ListRequired), Program.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            TodoList list = CurrentList ?? ChooseTaskDestination();
            if (list == null)
            {
                return;
            }

            if (!TryFinishPanelEdit())
            {
                return;
            }

            TodoItem item = new TodoItem
            {
                Title = L10n.Get(TextId.NewTask),
                Description = String.Empty
            };
            list.Items.Add(item);
            if (!TrySaveData(store, delegate { list.Items.Remove(item); }))
            {
                return;
            }
            LoadTasks();
            if (!tasksListBox.Items.Contains(item))
            {
                listsListBox.SelectedItem = list;
            }
            SelectTask(item);
            SetTaskDetailsVisibility(true);
            taskDetailsPanel.BeginEdit(true);
        }

        // Creates a subtask in the selected task and opens it in the details editor.
        private void AddSubtaskButton_Click(object sender, EventArgs e)
        {
            TodoItem selected = CurrentItem;
            if (selected == null || tasksListBox.SelectedItems.Count != 1 || !TryFinishPanelEdit())
            {
                return;
            }

            // Saving an open task editor can replace the selected task instance.
            TodoList list = store.Lists.Find(source => source.Items.Any(task => task.Id == selected.Id));
            if (list == null)
            {
                return;
            }
            TodoItem parent = list.Items.Find(task => task.Id == selected.Id);
            TodoSubtask subtask = new TodoSubtask { Title = L10n.Get(TextId.NewSubtask), Description = String.Empty };
            parent.Subtasks.Add(subtask);
            if (!TrySaveData(store, delegate { parent.Subtasks.Remove(subtask); }))
            {
                return;
            }
            tasksWithExpandedSubtasks.Add(parent.Id);
            LoadTasks();
            if (!tasksListBox.Items.Contains(parent))
            {
                listsListBox.SelectedItem = list;
            }
            SelectTask(parent, subtask);
            SetTaskDetailsVisibility(true);
            taskDetailsPanel.BeginEdit(true);
        }

        // Opens the details panel editor for the selected task or subtask.
        private void EditTaskButton_Click(object sender, EventArgs e)
        {
            TaskListBox.SubtaskRow child = tasksListBox.SelectedSubtask;
            TodoItem item = child == null ? CurrentItem : child.Parent;
            if (item == null)
            {
                return;
            }

            SetTaskDetailsVisibility(true);
            TodoSubtask subtask = child == null ? null : child.Subtask;
            if ((taskDetailsPanel.EditingTask != item || taskDetailsPanel.EditingSubtask != subtask) &&
                !TryFinishPanelEdit())
            {
                return;
            }
            taskDetailsPanel.BeginEdit();
        }

        // Saves the current draft before another task is opened for editing.
        private bool TryFinishPanelEdit(bool showEditor = true)
        {
            if (taskDetailsPanel.EditingTask == null)
            {
                return true;
            }
            if (finishingPanelEdit)
            {
                return false;
            }
            finishingPanelEdit = true;
            try
            {
                if (showEditor)
                {
                    SetTaskDetailsVisibility(true);
                }
                taskDetailsPanel.SaveEdit();
                return taskDetailsPanel.EditingTask == null;
            }
            finally
            {
                finishingPanelEdit = false;
            }
        }

        private TodoItem SaveTaskEditor(TodoItem item, TaskEditorForm editor)
        {
            TodoList list = store.Lists.Find(source => source.Items.Contains(item));
            if (list == null)
            {
                return null;
            }
            TodoItem updated = ReadTaskEditor(item, editor);
            int index = list.Items.IndexOf(item);
            list.Items[index] = updated;
            return TrySaveData(store, delegate { list.Items[index] = item; }) ? updated : null;
        }

        private TodoItem ReadTaskEditor(TodoItem item, TaskEditorForm editor)
        {
            List<string> tags = editor.TagIds;
            tags.RemoveAll(id => !store.Tags.Any(tag => tag.Id == id));
            TodoItem updated = item.WithTags(tags);
            updated.Title = editor.TaskTitle;
            updated.Description = editor.Description;
            updated.Subtasks = editor.Subtasks;
            updated.TitleColorIndex = editor.TitleColorIndex;
            updated.IsComplete = editor.IsComplete;
            ReminderSchedule.Update(updated, editor.ReminderUtc, editor.ReminderAdvanceMinutes);
            return updated;
        }

        // Deletes the selected tasks or delegates deletion to the selected subtask.
        private void DeleteTaskButton_Click(object sender, EventArgs e)
        {
            TaskListBox.SubtaskRow child = tasksListBox.SelectedSubtask;
            if (child != null)
            {
                DeleteSubtask(child);
                return;
            }

            TodoItem[] selected = tasksListBox.SelectedTasks();
            if (selected.Length == 0)
            {
                return;
            }

            DialogResult answer = MessageBox.Show(
                this,
                selected.Length == 1
                    ? L10n.Format(TextId.ConfirmDeleteTask, selected[0].Title)
                    : L10n.Format(TextId.ConfirmDeleteSelectedTasks, selected.Length),
                Program.AppName,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes)
            {
                return;
            }

            if (ChangeTaskLists(selected))
            {
                LoadTasks();
            }
        }

        // Confirms and removes a subtask from its parent task.
        private void DeleteSubtask(TaskListBox.SubtaskRow child)
        {
            DialogResult answer = MessageBox.Show(this, L10n.Format(TextId.ConfirmDeleteSubtask, child.Subtask.Title),
                Program.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes)
            {
                return;
            }

            List<TodoSubtask> subtasks = child.Parent.Subtasks;
            int index = subtasks.IndexOf(child.Subtask);
            subtasks.RemoveAt(index);
            if (TrySaveData(store, delegate { subtasks.Insert(index, child.Subtask); }))
            {
                if (subtasks.Count == 0)
                {
                    tasksWithExpandedSubtasks.Remove(child.Parent.Id);
                }
                ReloadSubtaskSelection(child.Parent, Math.Min(index, subtasks.Count - 1));
            }
        }

        // Reloads the task rows and selects the requested subtask when available.
        private void ReloadSubtaskSelection(TodoItem parent, int subtaskIndex)
        {
            int top = tasksListBox.TopIndex;
            LoadTasks();
            int row = tasksListBox.Items.IndexOf(parent);
            if (row >= 0)
            {
                row += 1 + subtaskIndex;
                tasksListBox.TopIndex = Math.Min(top, row);
                tasksListBox.SelectOnly(row);
            }
        }

        // Applies an explicit completion state to the selected tasks or subtask.
        private void MarkSelectionComplete(bool complete)
        {
            TaskListBox.SubtaskRow child = tasksListBox.SelectedSubtask;
            if (child != null)
            {
                SetSubtaskComplete(child, complete);
            }
            else
            {
                SetTasksComplete(tasksListBox.SelectedTasks(), complete);
            }
        }

        // Updates a subtask's completion state and refreshes the task rows and list count.
        private void SetSubtaskComplete(TaskListBox.SubtaskRow child, bool complete)
        {
            bool previous = child.Subtask.IsComplete;
            if (previous == complete)
            {
                return;
            }

            child.Subtask.IsComplete = complete;
            if (TrySaveData(store, delegate { child.Subtask.IsComplete = previous; }))
            {
                tasksListBox.Invalidate();
                listsListBox.Invalidate();
                UpdateTaskDetails(tasksListBox.SelectedTasks(), tasksListBox.SelectedSubtask);
                if (complete && !store.MuteNonReminderSounds)
                {
                    SoundPacks.Play(store.SoundFolder, SoundPacks.TaskCompleteFile);
                }
            }
        }

        // Confirms and removes completed tasks from the current view.
        private void DeleteCompletedTasksButton_Click(object sender, EventArgs e)
        {
            TodoList list = CurrentList;
            if (list == null || !list.Items.Exists(item => item.IsComplete))
            {
                return;
            }

            DialogResult answer = MessageBox.Show(
                this,
                L10n.Format(TextId.ConfirmDeleteCompletedTasks, list.Name),
                Program.AppName,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes)
            {
                return;
            }

            TodoItem[] selected = tasksListBox.SelectedTasks();
            int top = tasksListBox.TopIndex;
            List<TodoItem> previousItems = list.Items;
            list.Items = previousItems.FindAll(item => !item.IsComplete);
            if (TrySaveData(store, delegate { list.Items = previousItems; }))
            {
                LoadTasks();
                RestoreTaskSelection(selected, top);
            }
        }

        // Toggles completion for the clicked task or the selected group.
        private void TasksListBox_CompletionRequested(TodoItem clicked)
        {
            TodoItem[] selected = tasksListBox.SelectedTasks();
            if (clicked != null && !selected.Contains(clicked))
            {
                selected = new[] { clicked };
            }
            SetTasksComplete(selected, clicked == null ? selected.Any(item => !item.IsComplete) : !clicked.IsComplete);
        }

        // Updates task completion states, saves them, and refreshes the list.
        private void SetTasksComplete(TodoItem[] selected, bool complete, bool preserveMainSelection = false)
        {
            if (taskDetailsPanel.EditingTask != null && selected.Contains(taskDetailsPanel.EditingTask))
            {
                // Finish the draft before changing completion, since the task may disappear from a filtered view.
                HashSet<string> ids = new HashSet<string>(selected.Select(task => task.Id));
                if (!TryFinishPanelEdit())
                {
                    return;
                }
                selected = store.Lists.SelectMany(list => list.Items).Where(task => ids.Contains(task.Id)).ToArray();
            }
            TodoItem[] changed = selected.Where(item => item.IsComplete != complete).ToArray();
            if (changed.Length == 0)
            {
                return;
            }

            int previousIndex = tasksListBox.Items.IndexOf(changed[0]);
            int top = tasksListBox.TopIndex;
            foreach (TodoItem task in changed)
            {
                task.IsComplete = complete;
            }
            if (!TrySaveData(store, delegate
            {
                foreach (TodoItem task in changed)
                {
                    task.IsComplete = !complete;
                }
            }))
            {
                return;
            }

            if (preserveMainSelection)
            {
                RefreshMainTasksPreservingSelection();
            }
            else
            {
                LoadTasks();
                RestoreTaskSelection(selected, top);
            }
            if (complete)
            {
                if (!store.MuteNonReminderSounds)
                {
                    SoundPacks.Play(store.SoundFolder, SoundPacks.TaskCompleteFile);
                }
                if (!preserveMainSelection && selected.Length == 1)
                {
                    int nextRow = Math.Min(previousIndex, tasksListBox.Items.Count - 1);
                    if (nextRow >= 0)
                    {
                        TaskListBox.SubtaskRow child = tasksListBox.Items[nextRow] as TaskListBox.SubtaskRow;
                        if (child != null)
                        {
                            nextRow = tasksListBox.Items.IndexOf(child.Parent);
                        }
                    }
                    tasksListBox.SelectOnly(nextRow);
                }
            }
        }

        // Refreshes date-based views and picks the next due reminder to display.
        private void ReminderTimer_Tick(object sender, EventArgs e)
        {
            RefreshDatedMetaList();
            if (lastReminder.IsRunning && lastReminder.ElapsedMilliseconds < ReminderDisplayMilliseconds)
            {
                return;
            }

            DateTime now = DateTime.UtcNow;
            TodoList dueList = null;
            TodoItem dueTask = null;
            ReminderKind dueKind = ReminderKind.None;
            foreach (TodoList list in store.Lists)
            {
                foreach (TodoItem task in list.Items)
                {
                    ReminderKind kind = ReminderSchedule.GetDue(task, now);
                    if (kind > dueKind || (kind != ReminderKind.None && kind == dueKind && task.ReminderUtc < dueTask.ReminderUtc))
                    {
                        dueList = list;
                        dueTask = task;
                        dueKind = kind;
                    }
                }
            }

            if (dueTask != null)
            {
                ShowReminder(dueList, dueTask, dueKind);
            }
        }

        // Plays the reminder sound, shows a tray notification, and saves its delivery state.
        private void ShowReminder(TodoList list, TodoItem task, ReminderKind kind)
        {
            lastReminder.Restart();
            reminderTimer.Stop();
            try
            {
                bool advance = kind == ReminderKind.Advance;
                if (advance)
                {
                    task.AdvanceReminderDelivered = true;
                }
                else
                {
                    task.MainReminderDelivered = true;
                }

                SoundPacks.Play(store.SoundFolder, advance ? SoundPacks.ReminderFile : SoundPacks.AlarmFile);
                string title = L10n.Get(advance ? TextId.AdvanceReminder : TextId.Reminder);
                string message = task.Title + "\r\n" + list.Name + "\r\n" + ReminderSchedule.FormatLocalTime(task.ReminderUtc.Value);
                if (message.Length > 255)
                {
                    message = message.Substring(0, 252) + "...";
                }
                trayIcon.ShowBalloonTip(ReminderDisplayMilliseconds, title, message, ToolTipIcon.Info);
                SaveData();
            }
            finally
            {
                if (!exitRequested)
                {
                    reminderTimer.Start();
                }
            }
        }

        // Refreshes task actions when the selection changes.
        private void TasksListBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            UpdateTaskControls();
        }

        // Navigates to a task and optionally selects one of its subtasks.
        private void SelectTask(TodoItem item, TodoSubtask subtask = null)
        {
            if (item == null)
            {
                return;
            }
            int subtaskIndex = subtask == null ? -1 : item.Subtasks.IndexOf(subtask);
            bool reload = subtaskIndex >= 0 && tasksWithExpandedSubtasks.Add(item.Id);
            TodoList list = CurrentList;
            if (list != null && item.IsComplete && expandedCompletedLists.Add(list.Id))
            {
                reload = true;
            }
            if (reload)
            {
                LoadTasks();
            }
            int row = tasksListBox.Items.IndexOf(item);
            if (row >= 0)
            {
                row += subtaskIndex + 1;
            }
            tasksListBox.SelectOnly(row);
            if (subtaskIndex >= 0 && row >= 0)
            {
                Rectangle bounds = tasksListBox.GetItemRectangle(row);
                if (bounds.Top < 0 || bounds.Bottom > tasksListBox.ClientSize.Height)
                {
                    tasksListBox.TopIndex = row;
                }
            }
        }

        // Restores task selection and scroll position after a refresh.
        private void RestoreTaskSelection(TodoItem[] tasks, int top = 0)
        {
            HashSet<TodoItem> selected = new HashSet<TodoItem>(tasks);
            tasksListBox.SetTaskSelection(selected);
            if (tasksListBox.Items.Count == 0)
            {
                return;
            }

            tasksListBox.TopIndex = Math.Min(top, tasksListBox.Items.Count - 1);
            int first = tasksListBox.SelectedIndex;
            if (first >= 0 && !tasksListBox.SelectedIndices.Cast<int>().Any(index =>
                tasksListBox.ClientRectangle.IntersectsWith(tasksListBox.GetItemRectangle(index))))
            {
                tasksListBox.TopIndex = first;
            }
        }

        // Saves the current task store.
        private void SaveData()
        {
            TrySaveData(store);
        }

        // Reports a save failure and invokes the supplied rollback action if present.
        private bool TrySaveData(TodoStore value, Action onFailure = null)
        {
            try
            {
                storage.Save(value);
                detailsPreferencesTimer.Stop();
            }
            catch (Exception exception)
            {
                if (onFailure != null)
                {
                    onFailure();
                }
                MessageBox.Show(
                    this,
                    L10n.Get(TextId.SaveFailed) + "\r\n\r\n" + exception.Message,
                    Program.AppName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return false;
            }
            QueueWidgetRefresh();
            return true;
        }

        // Hides the window on a normal close and saves data when the application exits.
        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            RememberWindowSize();
            if (!exitRequested && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                SaveData();
                Hide();
                return;
            }

            exitRequested = true;
            reminderTimer.Stop();
            trayIcon.Visible = false;
            SaveData();
        }

        // Releases the main window's timer, tray icon, menus, and drawing resources.
        protected override void Dispose(bool disposing)
        {
            bool disposeResources = disposing && !resourcesDisposed;
            if (disposeResources)
            {
                resourcesDisposed = true;
                DisposeWidgets();
                reminderTimer.Dispose();
                detailsPreferencesTimer.Dispose();
                trayIcon.Dispose();
                trayMenu.Dispose();
                if (trayOpenImage != null)
                {
                    trayOpenImage.Dispose();
                }
                applicationMenu.Dispose();
                listMoveMenu.Dispose();
                taskMoveMenu.Dispose();
            }
            base.Dispose(disposing);
            if (disposeResources)
            {
                themeToolbarRenderer.Dispose();
                if (applicationIcon != null)
                {
                    applicationIcon.Dispose();
                }
            }
        }

    }
}
