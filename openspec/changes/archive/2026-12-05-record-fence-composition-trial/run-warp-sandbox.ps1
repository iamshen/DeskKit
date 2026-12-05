$ErrorActionPreference='Stop'
try {
    Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' |
        Select-Object ProductName,CurrentBuildNumber,UBR | ConvertTo-Json -Compress |
        Set-Content C:\results\version.json
    $env:PYTHONPATH='C:\fixture\tests\smoke'
    $p=Start-Process -FilePath 'C:\fixture\python\python.exe' -ArgumentList @('-X','utf8','-B','C:\fixture\probe.py','--exe','C:\fixture\probe.exe','--output','C:\results\measure.jsonl','--pairs','2','--driver','warp') -WindowStyle Hidden -PassThru -Wait -RedirectStandardOutput 'C:\results\stdout.txt' -RedirectStandardError 'C:\results\stderr.txt'
    if ($p.ExitCode -ne 0) { throw "Probe exit $($p.ExitCode)" }
    'PASS' | Set-Content 'C:\results\status.txt'
} catch {
    $_ | Out-String | Set-Content 'C:\results\status.txt'
} finally {
    shutdown.exe /s /t 0
}
