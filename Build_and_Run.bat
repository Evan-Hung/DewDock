@echo off
chcp 65001 >nul
setlocal
set "ROOT=%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "WPF=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF"
set "OUT=%ROOT%dist\DewDock.exe"

if not exist "%CSC%" (
    echo [ERROR] .NET Framework 4.x C# compiler not found at %CSC%
    pause
    exit /b 1
)

if not exist "%ROOT%dist" mkdir "%ROOT%dist"
if /i not "%~1"=="--no-run" taskkill /F /IM DewDock.exe >nul 2>&1

echo [DewDock] Compiling native 64-bit WPF binary...
set "ICON_ARG="
if exist "%ROOT%assets\DewDock.ico" set "ICON_ARG=/win32icon:"%ROOT%assets\DewDock.ico""
set "MANIFEST_ARG="
if exist "%ROOT%assets\DewDock.manifest" set "MANIFEST_ARG=/win32manifest:"%ROOT%assets\DewDock.manifest""
"%CSC%" /nologo /target:winexe /optimize+ /platform:x64 %ICON_ARG% %MANIFEST_ARG% ^
  /out:"%OUT%" ^
  /reference:"%WPF%\PresentationFramework.dll" ^
  /reference:"%WPF%\PresentationCore.dll" ^
  /reference:"%WPF%\WindowsBase.dll" ^
  /reference:"System.Xaml.dll" ^
  /reference:"System.Drawing.dll" ^
  /reference:"System.Windows.Forms.dll" ^
  /reference:"System.Core.dll" ^
  /reference:"Microsoft.CSharp.dll" ^
  "%ROOT%src\Program.cs" ^
  "%ROOT%src\Core\Config.cs" ^
  "%ROOT%src\Core\NativeWin32.cs" ^
  "%ROOT%src\Core\ShellIconHelper.cs" ^
  "%ROOT%src\Core\UpdateService.cs" ^
  "%ROOT%src\UI\AppleTheme.cs" ^
  "%ROOT%src\UI\ClockWindow.cs" ^
  "%ROOT%src\UI\GenieAnimator.cs" ^
  "%ROOT%src\UI\DesktopWidgetsWindow.cs" ^
  "%ROOT%src\UI\MiniStatusBarWindow.cs" ^
  "%ROOT%src\UI\WeatherLocationWindow.cs" ^
  "%ROOT%src\UI\OrderManagerWindow.cs" ^
  "%ROOT%src\UI\ControlCenterWindow.cs" ^
  "%ROOT%src\UI\LaunchpadWindow.cs" ^
  "%ROOT%src\UI\DockWindow.cs"

if errorlevel 1 (
    echo [ERROR] Build failed!
    pause
    exit /b 1
)

echo [DewDock] Build succeeded: %OUT%
if /i "%~1"=="--no-run" exit /b 0
start "" "%OUT%"
