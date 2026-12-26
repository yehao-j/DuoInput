@echo off
rem Build with the C# compiler that ships with Windows (.NET Framework 4.8). Nothing to install.
setlocal
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
set HERE=%~dp0
if not exist "%HERE%..\build" mkdir "%HERE%..\build"
"%FW%\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /langversion:5 /codepage:65001 ^
  /win32manifest:"%HERE%app.manifest" /win32icon:"%HERE%app.ico" ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Security.dll ^
  /r:"%FW%\System.Web.Extensions.dll" ^
  /resource:"%HERE%virtual-mouse\manage.ps1",manage.ps1 ^
  /resource:"%HERE%virtual-mouse\Device.cs",Device.cs ^
  /resource:"%HERE%virtual-mouse\DuoMouse.inf",DuoMouse.inf ^
  /resource:"%HERE%virtual-mouse\prebuilt\DuoMouse.dll",DuoMouse.dll ^
  /resource:"%HERE%virtual-mouse\prebuilt\DuoMouse.cat",DuoMouse.cat ^
  /out:"%HERE%..\build\DuoInput.exe" "%HERE%src\*.cs"
exit /b %ERRORLEVEL%
