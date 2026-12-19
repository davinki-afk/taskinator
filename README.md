# Taskinator

Taskinator is a desktop task manager for Windows. You can maintain several to-do lists, break tasks into smaller steps, and receive reminders in the Windows notification area. Taskinator stores your lists, tasks, and settings locally in your user profile.

## Lists and tasks

The menu bar contains **Settings**, **Search**, and **Help**. The primary part of the add, edit, and delete buttons follows the last active list or task pane. Their arrows open both available commands. These commands are also available by right-clicking the toolbar or the window's empty area. Drag the toolbar by its dotted grip to dock it against any edge of the window. Taskinator remembers its position. Under **Settings → Appearance → Toolbar appearance**, choose icons only, icons and text, or automatic mode (text on horizontal toolbars and icons on vertical toolbars).

1. Open the **+** menu on the toolbar and choose **Create list**. You can assign an icon to the list, rename it later with the pencil menu, and drag lists to reorder them.
2. Select a list and choose **Create task** from the **+** menu or press `Ctrl+N`. A task named **New task** is created immediately and its editor opens in the right pane. Enter a title and add a description, subtasks, and colored tags, then save your changes. You can choose a color for the task title, give each subtask its own description, and mark each subtask complete individually.
3. Use the checkboxes in the list to mark tasks complete. Completed tasks appear in a collapsible section. Use the toolbar's eraser to clear completed tasks in the current list, or the delete menu to remove selected tasks or a list. Drag tasks within a list to reorder them, or drop them onto another list's name to move them there. Right-click a list or task to create, edit, delete, or move items. When a single task is selected, **Add subtask** is available on the toolbar and in the task context menu. It creates a new subtask and opens its editor in the right pane.

The **All tasks** view brings together incomplete tasks from all lists, while **Completed tasks** shows completed tasks. **Today** and **This week** show incomplete tasks with reminders scheduled for the current day or the current calendar week, Monday through Sunday, in local time. Each built-in view displays the number of tasks it contains.

Open **Search** (`Ctrl+F`) to find a task by title, description, or tag, or a subtask by title or description. You can filter results by reminder date range and hide completed items. Select a result to go to the task or subtask in its list.

Select a task or subtask to read its details in the right pane. Drag the divider to resize the pane and use **Task details** on the toolbar to show or hide it. Choose the task or subtask command in the toolbar's pencil menu to open the selected item in the right-hand editor. Selecting another task saves the previous edits and displays the newly selected task. Under **Settings → Appearance → Lines in the task list**, choose which details appear beneath task names.

## Reminders and background operation

In the task editor, enable a reminder and set its date and time. **Early reminder** adds a second alert a specified number of minutes, hours, or days before the scheduled time. Taskinator shows a notification and plays a WAV file. Reminders go off for incomplete tasks while Taskinator is running, even if its window is hidden. If the scheduled time passes while Taskinator is closed, the main reminder appears the next time you start the app.

Closing the window keeps Taskinator running in the notification area. Double-click its icon to reopen the window, or choose **Exit** from the icon's menu to quit. In Settings, you can have Taskinator start when you sign in to Windows and choose whether it opens the main window at startup.

## Settings and data

- **Interface.** Taskinator supports Russian, English, Ukrainian, Belarusian, and Kazakh. You can choose the system theme or one of three Office 2003-style color schemes. In the Office themes, dialog buttons and list and task action buttons use vertical gradients, with yellow-orange highlights for hover, press, and selection. Disabled buttons use muted colors. The movable toolbar and menus use the professional Office-style renderer with matching gradients, embossed separators, menu icon margins, and distinct hover, pressed, and checked states. In Settings, you can also change keyboard shortcuts and choose whether the list counter includes all tasks or only incomplete tasks.
- **Sounds.** Under **Settings → Sounds**, you can select or import a folder containing WAV files. `taskcomplete.wav` plays when you complete a task, `reminder.wav` plays for an early reminder, and `alarm.wav` plays at the scheduled time. If a file is missing or cannot be played, Taskinator uses the corresponding sound from `sounds/default`. You can turn off the task completion sound separately.
- **Storage.** Taskinator automatically saves tasks and settings to `%APPDATA%\Taskinator\lists.xml`. Copy this file to back up your tasks and settings.
- **Import and export.** Under **Settings → Import and export**, you can export lists, tasks, subtasks, and tags in Taskinator's XML or CSV format. Importing adds records with new IDs and keeps the existing records. Click **OK** to apply the import.
- **Help.** Choose **Help → Help Topics** to open the local CHM guide in the interface language.

## Libraries and tools

| Component | Purpose |
| --- | --- |
| C# and .NET Framework 4.0 | Main application. `System.Core` provides LINQ, while `System.Xml` and `XmlSerializer` handle data storage and exchange. The project includes its own CSV handling code. |
| Windows Forms (`System.Windows.Forms`) and GDI+ (`System.Drawing`) | Windows, editors, the notification area icon, and interface rendering. |
| Win32 API | WAV playback through `winmm.dll` and Windows integration, including bringing an existing app window to the foreground. |
| Win32++ 9.6.1 | Optional C++ library by David Nash for the toolbar gradient. The project includes the headers and license. On Windows 7 and later, Taskinator uses a DLL that matches the process architecture if one is available. Otherwise, GDI+ draws the gradient. [Native module documentation](src/native/README.md) |
| Microsoft HTML Help Workshop and Inno Setup | Compile the CHM help files and package the installer, respectively. |

The main application uses standard .NET Framework assemblies and builds without NuGet packages.

Office dialog and action buttons cache their backgrounds by state for the current theme and button size. For disabled buttons, the cache also includes the dimmed icon. Text, enabled icons, and keyboard focus cues are drawn on each repaint.

## Credits

- Author: Nordy.
- Developed with the assistance of GPT-6.2 Sol.
- Icons by [Yusuke Kamiyamane](https://p.yusukekamiyamane.com/index.html.en).
- Taskinator logo by [Daniel Myslivets](https://myslivets.com/).

## Build and run

Taskinator requires the full version of **.NET Framework 4.0** or a later **4.x** version. For Windows XP SP3, use a build without the native Win32++ module.

### Build the application

On Windows, install MSBuild, a C# compiler, and the **.NET Framework 4.0** development tools with reference assemblies, such as those included with Visual Studio 2010. Open [Taskinator.sln](src/Taskinator.sln) and build the `Release` configuration. You can also run the following command from the repository root in a Visual Studio Developer Command Prompt.

```bat
msbuild src\Taskinator.csproj /p:Configuration=Release /p:Platform=AnyCPU /p:BuildWin32xxTheme=false
```

Run `src\bin\Release\Taskinator.exe`. For a debug build, replace `Release` with `Debug`. If you move the app, copy the entire output directory so the `icons`, `lang`, `sounds`, and `help` folders stay next to the executable. The build copies the precompiled CHM files automatically. If you edit the help source, rebuild `Taskinator.hhp` for the relevant language in HTML Help Workshop before building the app.

### Build with Win32++

The native module also requires the x86 and x64 C++ build tools and the Windows SDK. Run the following command from the repository root in a Visual Studio Developer Command Prompt.

```bat
msbuild src\Taskinator.csproj /p:Configuration=Release /p:Platform=AnyCPU /p:BuildWin32xxTheme=true
```

The output directory will contain `Win32xxTheme.x86.dll`, `Win32xxTheme.x64.dll`, and `Win32xx-License.txt`.

### Build the installer

Build the app in the `Release` configuration. Open a command prompt in the repository root and copy the build output and license into `installer/Taskinator`, which the installer script uses as its source. Run the **Inno Setup 5.6.1 (Unicode)** compiler. Specify the full path to `ISCC.exe` if it is missing from `PATH`.

```bat
xcopy src\bin\Release installer\Taskinator /E /I /Y
copy /Y LICENSE installer\Taskinator\LICENSE
ISCC.exe installer\Taskinator.iss
```

The installer is written to `installer\Output\Taskinator-Setup.exe`. The script packages the executable, icons, translations, default sounds, and CHM help files. The installer also includes the Win32++ DLLs and their license when they are present in the source directory.

### Build release packages with GitHub Actions

Open **Actions → Build Taskinator → Run workflow**, select the source branch and enter the release version (for example, `1.3` or `1.3.1`). Enable `native_theme` to include the x86 and x64 Win32++ DLLs for Windows 7 and later. Leave it disabled for the Windows XP SP3 build.

After the workflow completes, open **Releases → Taskinator <version>**. The workflow reuses an existing release (including drafts) with tag `<version>` or `v<version>`, preserving its title, description and publication state while replacing matching files. If neither tag has a release, it creates `v<version>` with an empty description for you to edit. The release contains:

- `Taskinator-<version>-Setup.exe` — the Windows installer.
- `Taskinator-<version>-Release.zip` — the ready-to-run application, containing the executable, resources, help and license.
- `Taskinator-<version>-InstallerKit.zip` — the compiled application in the `Taskinator` directory, the versioned Inno Setup script and installer artwork. Extract it and compile `Taskinator.iss` with Inno Setup 5.6.1 (Unicode) to rebuild the installer.

The workflow applies the selected version to the application, Windows manifest, installer and package filenames.
