using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Xml.Serialization;

namespace Taskinator
{
    public enum ToolbarDisplayMode
    {
        Automatic,
        IconsOnly,
        IconsAndText
    }

    [Serializable]
    public class TodoStore
    {
        internal const int DefaultWindowWidth = 960;
        internal const int DefaultWindowHeight = 560;
        internal const int DefaultListColumnWidth = 205;
        internal const int DefaultTaskDetailsWidth = 275;

        // Creates an empty store with the default application settings.
        public TodoStore()
        {
            Lists = new List<TodoList>();
            Tags = new List<TodoTag>();
            Widgets = new List<WidgetSettings>();
            ShortcutOverrides = new List<ShortcutBinding>();
            Language = "ru";
            Theme = ThemeStyle.DefaultKey;
            CountOnlyIncompleteTasks = true;
            ShowTaskDetails = true;
            WindowWidth = DefaultWindowWidth;
            WindowHeight = DefaultWindowHeight;
            ListColumnWidth = DefaultListColumnWidth;
            TaskDetailsWidth = DefaultTaskDetailsWidth;
            ToolbarDock = "Top";
            ShowTaskDescriptions = true;
            ShowTaskSubtaskProgress = true;
            ShowTaskTags = true;
            ShowTaskReminders = true;
            ShowTaskSources = true;
            StartWithWindows = true;
            ShowWindowOnStartup = true;
            SoundFolder = SoundPacks.DefaultFolder;
        }

        public List<TodoList> Lists { get; set; }
        public List<TodoTag> Tags { get; set; }
        public List<WidgetSettings> Widgets { get; set; }
        [DefaultValue("ru")]
        public string Language { get; set; }
        [DefaultValue(ThemeStyle.DefaultKey)]
        public string Theme { get; set; }
        [DefaultValue(true)]
        public bool CountOnlyIncompleteTasks { get; set; }
        [DefaultValue(false)]
        public bool ShowSeparateSubtaskCount { get; set; }
        [DefaultValue(true)]
        public bool ShowTaskDetails { get; set; }
        [DefaultValue(DefaultWindowWidth)]
        public int WindowWidth { get; set; }
        [DefaultValue(DefaultWindowHeight)]
        public int WindowHeight { get; set; }
        [DefaultValue(false)]
        public bool WindowMaximized { get; set; }
        [DefaultValue(DefaultListColumnWidth)]
        public int ListColumnWidth { get; set; }
        [DefaultValue(DefaultTaskDetailsWidth)]
        public int TaskDetailsWidth { get; set; }
        [DefaultValue("Top")]
        public string ToolbarDock { get; set; }
        [DefaultValue(0)]
        public int ToolbarOffset { get; set; }
        [DefaultValue(ToolbarDisplayMode.Automatic)]
        public ToolbarDisplayMode ToolbarDisplay { get; set; }
        [DefaultValue(true)]
        public bool ShowTaskDescriptions { get; set; }
        [DefaultValue(true)]
        public bool ShowTaskSubtaskProgress { get; set; }
        [DefaultValue(true)]
        public bool ShowTaskTags { get; set; }
        [DefaultValue(true)]
        public bool ShowTaskReminders { get; set; }
        [DefaultValue(true)]
        public bool ShowTaskSources { get; set; }
        [DefaultValue(true)]
        public bool StartWithWindows { get; set; }
        [DefaultValue(true)]
        public bool ShowWindowOnStartup { get; set; }
        [DefaultValue(SoundPacks.DefaultFolder)]
        public string SoundFolder { get; set; }
        [DefaultValue(false)]
        public bool MuteNonReminderSounds { get; set; }
        public List<ShortcutBinding> ShortcutOverrides { get; set; }

        // Omits shortcut overrides from XML when there are none.
        public bool ShouldSerializeShortcutOverrides()
        {
            return ShortcutOverrides.Count != 0;
        }

        public bool ShouldSerializeWidgets()
        {
            return Widgets.Count != 0;
        }

        // Merges missing tags, lists, and tasks from another store by ID.
        internal void AddMissing(TodoStore source)
        {
            HashSet<string> tagIds = new HashSet<string>(Tags.Select(tag => tag.Id));
            foreach (TodoTag tag in source.Tags)
            {
                if (tagIds.Add(tag.Id))
                {
                    Tags.Add(tag);
                }
            }

            Dictionary<string, TodoList> lists = Lists.ToDictionary(list => list.Id);
            HashSet<string> taskIds = new HashSet<string>(Lists.SelectMany(list => list.Items).Select(task => task.Id));
            foreach (TodoList incoming in source.Lists)
            {
                TodoList list;
                if (!lists.TryGetValue(incoming.Id, out list))
                {
                    list = new TodoList { Id = incoming.Id, Name = incoming.Name, IconKey = incoming.IconKey };
                    lists.Add(list.Id, list);
                    Lists.Add(list);
                }
                foreach (TodoItem task in incoming.Items)
                {
                    if (taskIds.Add(task.Id))
                    {
                        list.Items.Add(task);
                    }
                }
            }
        }

        // Removes task references to tags that are absent from the store.
        internal void RemoveMissingTags()
        {
            HashSet<string> activeTags = new HashSet<string>();
            foreach (TodoTag tag in Tags)
            {
                activeTags.Add(tag.Id);
            }
            foreach (TodoList list in Lists)
            {
                for (int i = 0; i < list.Items.Count; i++)
                {
                    TodoItem task = list.Items[i];
                    List<string> retained = task.TagIds.FindAll(activeTags.Contains);
                    if (retained.Count != task.TagIds.Count)
                    {
                        list.Items[i] = task.WithTags(retained);
                    }
                }
            }
        }
    }

    [Serializable]
    public class WidgetSettings
    {
        public WidgetSettings()
        {
            Width = 320;
            Height = 350;
        }

        public string ListId { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        [DefaultValue(false)]
        public bool AlwaysOnTop { get; set; }
    }

    [Serializable]
    public class ShortcutBinding
    {
        [XmlAttribute]
        public string Action { get; set; }
        [XmlAttribute]
        public int KeyData { get; set; }
    }

    [Serializable]
    public class TodoTag
    {
        // Creates a tag with a new identifier and default color.
        public TodoTag()
        {
            Id = Guid.NewGuid().ToString("N");
        }

        public string Id { get; set; }
        public string Name { get; set; }
        public int ColorIndex { get; set; }

        // Returns the tag name for display.
        public override string ToString()
        {
            return Name ?? String.Empty;
        }
    }

    [Serializable]
    public class TodoList
    {
        // Creates a list with a new identifier and an empty task collection.
        public TodoList()
        {
            Id = Guid.NewGuid().ToString("N");
            Items = new List<TodoItem>();
        }

        public string Id { get; set; }
        public string Name { get; set; }
        public string IconKey { get; set; }
        public List<TodoItem> Items { get; set; }

        // Returns the sidebar count, using each task's and subtask's own completion state.
        internal string GetCountText(bool onlyIncomplete, bool separateSubtasks)
        {
            int tasks = onlyIncomplete ? Items.Count(task => !task.IsComplete) : Items.Count;
            int subtasks = Items.Sum(task => onlyIncomplete
                ? task.Subtasks.Count(subtask => !subtask.IsComplete) : task.Subtasks.Count);
            return FormatCount(tasks, subtasks, separateSubtasks);
        }

        // Formats the counts for a list or its completed section.
        internal static string FormatCount(int tasks, int subtasks, bool separateSubtasks)
        {
            int total = tasks + subtasks;
            if (total == 0)
            {
                return String.Empty;
            }
            return separateSubtasks ? String.Format("{0}/{1}", tasks, subtasks) : total.ToString();
        }

        // Returns the list name for display.
        public override string ToString()
        {
            return Name;
        }
    }

    [Serializable]
    public class TodoItem
    {
        // Creates a task with a new identifier and initializes its collections.
        public TodoItem()
        {
            Id = Guid.NewGuid().ToString("N");
            CreatedAt = DateTime.Now;
            TagIds = new List<string>();
            Subtasks = new List<TodoSubtask>();
            TitleColorIndex = -1;
        }

        public string Id { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public List<TodoSubtask> Subtasks { get; set; }
        // Read by Storage when opening files written by the single-tag version.
        public string TagId { get; set; }
        public List<string> TagIds { get; set; }
        [DefaultValue(-1)]
        public int TitleColorIndex { get; set; }
        public bool IsComplete { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ReminderUtc { get; set; }
        [DefaultValue(0)]
        public int ReminderAdvanceMinutes { get; set; }
        [DefaultValue(false)]
        public bool AdvanceReminderDelivered { get; set; }
        [DefaultValue(false)]
        public bool MainReminderDelivered { get; set; }

        // Writes the reminder time to XML only when one is scheduled.
        public bool ShouldSerializeReminderUtc()
        {
            return ReminderUtc.HasValue;
        }

        // Writes the subtasks to XML only when the task has subtasks.
        public bool ShouldSerializeSubtasks()
        {
            return Subtasks.Count != 0;
        }

        // Copies the task while replacing its tag references.
        internal TodoItem WithTags(List<string> tagIds)
        {
            TodoItem copy = (TodoItem)MemberwiseClone();
            copy.TagIds = tagIds;
            return copy;
        }
    }

    [Serializable]
    public class TodoSubtask
    {
        public string Title { get; set; }
        // Keep the element name used by existing XML files.
        [XmlElement("Comment")]
        public string Description { get; set; }

        [DefaultValue(false)]
        public bool IsComplete { get; set; }
    }
}
