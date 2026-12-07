# Taskinator Beta Interface

Taskinator Beta Interface is a desktop task manager for Windows. You can maintain several to-do lists, break tasks into smaller steps, and receive reminders in the Windows notification area. Taskinator stores your lists, tasks, and settings locally in your user profile.

The main window shows a task details pane on the right. Select a task or subtask to read its details. Drag the divider between the task list and the details pane to resize it. Close the pane with **×** and reopen it with **Task details** on the toolbar. Use the pencil in the pane to open the full task editor. You can change the name, title color, description, subtasks, tags, reminder, and completion state there. For a selected subtask, the pencil opens its name and description fields. Under **Settings → Appearance → Lines in the task list**, choose which details appear beneath task names. To bring tasks from the standard edition into the beta, import its XML or CSV export under **Settings → Import and export**. The beta uses its own data file and startup setting. Startup is off by default for a fresh beta profile.

## Lists and tasks

1. Click **+** below **My lists** to create a list. You can assign an icon to the list, rename it later, and drag lists to reorder them.
2. Select a list and click **+** above the task pane or press `Ctrl+N`. In the task editor, enter a title and add a description, subtasks, and colored tags. You can choose a color for the task title, give each subtask its own description, and mark each subtask complete individually.
3. Use the checkboxes in the list to mark tasks complete. Completed tasks appear in a collapsible section, where you can reopen or delete them. Drag tasks within a list to reorder them, or drop them onto another list's name to move them there. You can also move tasks from the context menu.

The **All tasks** and **Completed tasks** views bring together tasks from all lists. **Today** and **This week** show tasks with reminders scheduled for the current day or the current calendar week, Monday through Sunday, in local time.

Open **Search** (`Ctrl+F`) to find a task by title, description, or tag, or a subtask by title or description. You can filter results by reminder date range and hide completed items. Select a result to go to the task or subtask in its list.

## Reminders and background operation

In the task editor, enable a reminder and set its date and time. **Early reminder** adds a second alert a specified number of minutes, hours, or days before the scheduled time. Taskinator shows a notification and plays a WAV file. Reminders go off for incomplete tasks while Taskinator is running, even if its window is hidden. If the scheduled time passes while Taskinator is closed, the main reminder appears the next time you start the app.

Closing the window keeps Taskinator running in the notification area. Double-click its icon to reopen the window, or choose **Exit** from the icon's menu to quit. In Settings, you can have Taskinator start when you sign in to Windows and choose whether it opens the main window at startup.

## Settings and data

- **Interface.** Taskinator supports Russian, English, Ukrainian, Belarusian, and Kazakh. You can choose the system theme or one of three Office 2003-style color schemes. In the Office themes, dialog buttons and list and task action buttons use vertical gradients, with yellow-orange highlights for hover, press, and selection. Disabled buttons use muted colors. The top toolbar uses its own theme renderer. In Settings, you can also change keyboard shortcuts and choose whether the list counter includes all tasks or only incomplete tasks.
- **Sounds.** Under **Settings → Sounds**, you can select or import a folder containing WAV files. `taskcomplete.wav` plays when you complete a task, `reminder.wav` plays for an early reminder, and `alarm.wav` plays at the scheduled time. If a file is missing or cannot be played, Taskinator uses the corresponding sound from `sounds/default`. You can turn off the task completion sound separately.
- **Storage.** Taskinator Beta Interface automatically saves tasks and settings to `%APPDATA%\Taskinator Beta Interface\lists.xml`. Copy this file to back up your tasks and settings.
- **Import and export.** Under **Settings → Import and export**, you can export lists, tasks, subtasks, and tags in Taskinator's XML or CSV format. Importing adds records with new IDs and keeps the existing records. Click **OK** to apply the import.
- **Help.** Choose **Help → Help Topics** to open the local CHM guide in the interface language.

## Libraries and tools

| Component | Purpose |
| --- | --- |
| C# and .NET Framework 4.0 | Main application. `System.Core` provides LINQ, while `System.Xml` and `XmlSerializer` handle data storage and exchange. The project includes its own CSV handling code. |
| Windows Forms (`System.Windows.Forms`) and GDI+ (`System.Drawing`) | Windows, editors, the notification area icon, and interface rendering. |
| Win32 API | WAV playback through `winmm.dll` and Windows integration, including bringing an existing app window to the foreground. |
| Win32++ 9.6.1 | Optional C++ library by David Nash for the toolbar gradient. The project includes the headers and license. On Windows 7 and later, Taskinator uses a DLL that matches the process architecture if one is available. Otherwise, GDI+ draws the gradient. [Native module documentation](native/README.md) |
| Microsoft HTML Help Workshop and Inno Setup | Compile the CHM help files and package the installer, respectively. |

The main application uses standard .NET Framework assemblies and builds without NuGet packages.

Office dialog and action buttons cache their backgrounds by state for the current theme and button size. For disabled buttons, the cache also includes the dimmed icon. Text, enabled icons, and keyboard focus cues are drawn on each repaint.

## Icon and logo credits

- Icons by [Yusuke Kamiyamane](https://p.yusukekamiyamane.com/index.html.en).
- Taskinator logo by [Daniel Myslivets](https://myslivets.com/).

## Build and run

Taskinator requires the full version of **.NET Framework 4.0** or a later **4.x** version. For Windows XP SP3, use a build without the native Win32++ module.

### Build the application

On Windows, install MSBuild, a C# compiler, and the **.NET Framework 4.0** development tools with reference assemblies, such as those included with Visual Studio 2010. Open [Taskinator.sln](../Taskinator.sln) and build the `Release` configuration. You can also run the following command from the solution directory in a Visual Studio Developer Command Prompt.

```bat
msbuild Taskinator\Taskinator.csproj /p:Configuration=Release /p:Platform=AnyCPU /p:BuildWin32xxTheme=false
```

Run `Taskinator\bin\Release\Taskinator Beta Interface.exe`. For a debug build, replace `Release` with `Debug`. If you move the app, copy the entire output directory so the `icons`, `lang`, `sounds`, and `help` folders stay next to the executable. The build copies the precompiled CHM files automatically. If you edit the help source, rebuild `Taskinator.hhp` for the relevant language in HTML Help Workshop before building the app.

### Build with Win32++

The native module also requires the x86 and x64 C++ build tools and the Windows SDK. Run the following command from the solution directory in a Visual Studio Developer Command Prompt.

```bat
msbuild Taskinator\Taskinator.csproj /p:Configuration=Release /p:Platform=AnyCPU /p:BuildWin32xxTheme=true
```

The output directory will contain `Win32xxTheme.x86.dll`, `Win32xxTheme.x64.dll`, and `Win32xx-License.txt`.

### Build the installer

Build the app in the `Release` configuration. Open a command prompt in the directory containing `Taskinator.csproj` and update the `Taskinator` folder that the installer script uses as its source. Run the **Inno Setup 5.6.1 (Unicode)** compiler. Specify the full path to `ISCC.exe` if it is missing from `PATH`.

```bat
xcopy bin\Release Taskinator /E /I /Y
ISCC.exe Taskinator.iss
```

The installer is written to `Output\Taskinator-Beta-Interface-Setup.exe`. The script packages the executable, icons, translations, default sounds, and CHM help files. To distribute a build with the Win32++ DLLs, you can ship the entire MSBuild output directory.
