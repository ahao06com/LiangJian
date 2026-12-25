@echo off
setlocal
cd /d "%~dp0.."
set FW=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319
if not exist "%FW%\csc.exe" set FW=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319
if not exist build mkdir build
"%FW%\csc.exe" /nologo /target:exe /optimize+ /codepage:65001 ^
  /r:"%FW%\WPF\PresentationCore.dll" /r:"%FW%\WPF\PresentationFramework.dll" /r:"%FW%\WPF\WindowsBase.dll" ^
  /r:"%FW%\System.Xaml.dll" /r:"%FW%\System.dll" /r:"%FW%\System.Core.dll" ^
  /out:build\make-icon.exe tools\make-icon.cs
if errorlevel 1 exit /b 1
build\make-icon.exe assets\icon.ico build\icon-preview
if errorlevel 1 exit /b 1
echo Icon updated: assets\icon.ico
