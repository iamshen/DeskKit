@echo off
setlocal
pushd "%~dp0"
cl /nologo /W4 /WX /O1 /MT /EHsc /std:c++17 /utf-8 /Feprobe.exe probe.cpp /link user32.lib gdi32.lib ole32.lib uuid.lib
set "probe_status=%errorlevel%"
popd
exit /b %probe_status%
