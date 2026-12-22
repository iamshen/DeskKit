@echo off
setlocal
set "vswhere=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
for /f "usebackq delims=" %%V in (`"%vswhere%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "toolchain=%%V"
if not defined toolchain exit /b 1
call "%toolchain%\VC\Auxiliary\Build\vcvars64.bat" >nul
if errorlevel 1 exit /b 1
rc /nologo /i "%~1" /fo "%~1\GuardVersion.res" "%~dp0GuardVersion.rc"
if errorlevel 1 exit /b 1
cl /nologo /W4 /WX /O1 /MT /guard:cf /Fo"%~1\IconWatchdog.obj" /Fe"%~1\DeskKit.Guard.exe" "%~dp0IconWatchdog.c" "%~1\GuardVersion.res" /link /Brepro /SUBSYSTEM:WINDOWS /ENTRY:GuardEntry /guard:cf /INCLUDE:_load_config_used kernel32.lib
exit /b %errorlevel%
