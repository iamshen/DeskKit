@echo off
call "C:\Program Files\Microsoft Visual Studio\18\Enterprise\VC\Auxiliary\Build\vcvars64.bat" >nul
if errorlevel 1 exit /b 1
cl /nologo /W4 /O1 /MT /EHsc /utf-8 /Feprobe.exe probe.cpp /link /MANIFEST:EMBED /MANIFESTINPUT:probe.manifest user32.lib gdi32.lib ole32.lib comctl32.lib
exit /b %errorlevel%
