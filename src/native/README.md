# Taskinator themes and Win32++

In Taskinator, open **Settings → Appearance**. You can choose the system theme or one of three Office 2003-style color schemes. Blue is the default. Click **OK** to apply the selected theme and save it to `%APPDATA%\Taskinator\lists.xml`.

On Windows 7 and later, the toolbar uses `Win32xx::CDC::GradientFill` to draw the gradient if the application directory contains a DLL that matches the process architecture. Windows XP SP3, Windows Vista, and builds without the C++ components use GDI+ for the gradient. List headers have a solid background. The system theme and high contrast mode use Windows colors.

## Build with Win32++

Use a Visual Studio Developer Command Prompt with the **Desktop development with C++** workload and the .NET Framework 4.0 build tools. Run the following command from the directory containing `Taskinator.csproj`.

```bat
msbuild Taskinator.csproj /p:Configuration=Release /p:BuildWin32xxTheme=true
```

The build copies both DLLs and `Win32xx-License.txt` to the output directory. For a Windows XP SP3 release, build the project with `/p:BuildWin32xxTheme=false`.

The `Win32xx` directory contains the [Win32++ 9.6.1](https://github.com/DavidNash2024/Win32xx/releases/tag/v9.6.1) headers used by the native project, along with the license.
