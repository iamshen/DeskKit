$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'Run only in Windows Sandbox.' }
try {
    Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' |
        Select-Object CurrentBuildNumber, UBR | ConvertTo-Json -Compress | Set-Content C:\results\version.json
    $env:PYTHONPATH = 'C:\fixture'
    $python = Start-Process -FilePath 'C:\fixture\python\python.exe' -ArgumentList @('-X','utf8','-B','C:\fixture\probe.py','--app','C:\fixture\probe.exe','--out','C:\results\pairs.jsonl','--pairs','3') -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput 'C:\results\stdout.txt' -RedirectStandardError 'C:\results\stderr.txt'
    if ($python.ExitCode -ne 0) { throw "Probe process exit $($python.ExitCode)" }
    'PASS' | Set-Content C:\results\status.txt
}
catch { $_ | Out-String | Set-Content C:\results\status.txt }
finally { shutdown.exe /s /t 0 }
