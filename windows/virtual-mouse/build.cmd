@echo off
rem Use a VS x64 Native Tools prompt with the Windows SDK and WDK installed.
setlocal
cd /d "%~dp0"
if not defined WindowsSdkDir exit /b 2
set KIT=%WindowsSdkDir%
set VER=%WindowsSDKVersion%
set OUT=%~dp0..\..\build\virtual-mouse
if not exist "%OUT%" mkdir "%OUT%"
cl.exe /nologo /c /O2 /W4 /D_AMD64_ /DUNICODE /D_UNICODE /DWIN32_LEAN_AND_MEAN /D_WIN32_WINNT=0x0A00 /DUMDF_DRIVER=2 /DUMDF_VERSION_MAJOR=2 /DUMDF_VERSION_MINOR=15 ^
 /I"%KIT%Include\wdf\umdf\2.15" /I"%KIT%Include\%VER%km" /I"%KIT%Include\%VER%shared" ^
 /Fo"%OUT%\DuoMouse.obj" DuoMouse.c || exit /b 1
link.exe /nologo /dll /noentry /machine:x64 /subsystem:windows,10.0 /dynamicbase /nxcompat /highentropyva /release /opt:ref ^
 /include:FxDriverEntryUm /out:"%OUT%\DuoMouse.dll" "%OUT%\DuoMouse.obj" ^
 "%KIT%Lib\wdf\umdf\x64\2.15\WdfDriverStubUm.lib" ntdll.lib kernel32.lib mincore.lib || exit /b 1
copy /y DuoMouse.inf "%OUT%\" >nul
exit /b %ERRORLEVEL%
