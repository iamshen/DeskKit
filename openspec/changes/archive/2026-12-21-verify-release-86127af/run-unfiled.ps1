$ErrorActionPreference='Stop'
try {
    New-Item -ItemType Directory C:\DeskKit | Out-Null
    Copy-Item C:\fixture\*.exe,C:\fixture\*.dll C:\DeskKit
    New-Item -ItemType File C:\DeskKit\portable.flag | Out-Null
    Start-Sleep -Seconds 3
    & C:\python\python.exe -u C:\fixture\run.py *> C:\results\output.txt
    $LASTEXITCODE | Set-Content C:\results\exit.txt
} catch { $_ | Out-String | Set-Content C:\results\failure.txt }
for ($i=0; $i -lt 100; $i++) {
    if (Test-Path C:\results\confirmed.txt) { break }
    Start-Sleep -Milliseconds 500
}
shutdown.exe /s /t 0
