@echo off
rem Makes PageSaver.exe on this PC with the C# compiler that comes with Windows. Nothing to install.
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (echo The Windows C# compiler wasn't found. & pause & exit /b 1)
"%CSC%" /nologo @build.rsp /out:..\PageSaver.exe Core.cs Sheet.cs Library.cs Engine.cs Watch.cs Portable.cs Update.cs Api.cs Browser.cs Parts.cs Ui.cs App.cs
if errorlevel 1 (echo Build failed. If Page Saver is open, close it and try again. & pause & exit /b 1)
echo Done. PageSaver.exe is in the folder above this one.
start "" "..\PageSaver.exe"
