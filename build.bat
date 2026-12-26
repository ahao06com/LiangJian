@echo off
setlocal
cd /d "%~dp0"

set FW=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319
if not exist "%FW%\csc.exe" set FW=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319
if not exist "%FW%\csc.exe" (
  echo [ERROR] .NET Framework 4.x not found.
  exit /b 1
)

if not exist dist mkdir dist

echo [1/2] Building LiangJian.exe...
"%FW%\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 /win32icon:assets\icon.ico ^
  /r:"%FW%\WPF\PresentationCore.dll" /r:"%FW%\WPF\PresentationFramework.dll" /r:"%FW%\WPF\WindowsBase.dll" ^
  /r:"%FW%\System.Xaml.dll" /r:"%FW%\System.dll" /r:"%FW%\System.Core.dll" /r:"%FW%\System.Windows.Forms.dll" /r:"%FW%\System.Drawing.dll" ^
  /out:dist\LiangJian.exe Rack.cs Meters.cs Reminders.cs HeatHistory.cs FindNotes.cs Sorter.cs Zones.cs Media.cs Chime.cs
if errorlevel 1 goto :fail

echo [2/2] Building Thermometer.exe...
"%FW%\csc.exe" /nologo /target:exe /optimize+ /codepage:65001 ^
  /r:"%FW%\System.dll" /r:"%FW%\System.Core.dll" /r:"%FW%\System.Management.dll" ^
  /out:dist\Thermometer.exe Thermometer.cs
if errorlevel 1 goto :fail

echo.
echo Done: dist\LiangJian.exe  +  dist\Thermometer.exe
exit /b 0

:fail
echo.
echo [ERROR] Build failed.
exit /b 1
