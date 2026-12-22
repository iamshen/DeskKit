@echo off
setlocal
set "vswhere=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
for /f "usebackq delims=" %%V in (`"%vswhere%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "toolchain=%%V"
if not defined toolchain exit /b 1
call "%toolchain%\VC\Auxiliary\Build\vcvars64.bat" >nul
if errorlevel 1 exit /b 1
set "resource="
if exist SigningVersion.rc (
    rc /nologo /fo SigningVersion.res SigningVersion.rc
    if errorlevel 1 exit /b 1
    set "resource=SigningVersion.res"
)
cl /nologo /W4 /WX /O1 /utf-8 /MT /LD /guard:cf /EHsc /FoDeskKit.DesktopPrimaryMenu.obj /FeDeskKit.DesktopPrimaryMenu.dll DesktopPrimaryMenu.cpp %resource% /link /EXPORT:DllGetClassObject,PRIVATE /EXPORT:DllCanUnloadNow,PRIVATE /guard:cf shlwapi.lib ole32.lib uuid.lib advapi32.lib
exit /b %errorlevel%
