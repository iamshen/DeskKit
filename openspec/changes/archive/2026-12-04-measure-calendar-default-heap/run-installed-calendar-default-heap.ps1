$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path -LiteralPath 'C:\results' -PathType Container)) {
    throw 'Run in Windows Sandbox with the calendar heap fixture and results mappings.'
}

try {
    $msi = Start-Process -FilePath msiexec.exe -ArgumentList '/i C:\package\DeskKit-x64.msi /qn /norestart /l*v C:\results\install.log' `
        -WindowStyle Hidden -Wait -PassThru
    if ($msi.ExitCode -ne 0) { throw "MSI install returned $($msi.ExitCode)." }
    $installed = Join-Path $env:LOCALAPPDATA 'Programs\DeskKit'
    $app = Join-Path $installed 'DeskKit.exe'
    $cli = Join-Path $installed 'deskkit-cli.exe'
    Get-FileHash -LiteralPath $app, $cli | Format-List | Out-File -FilePath 'C:\results\installed-hashes.txt'
    $args = '-X utf8 -B C:\fixture\tests\calendar-default-heap.py --app "{0}" --cli "{1}" --output C:\results\measurements.jsonl --installed --summary-only' -f $app, $cli
    $test = Start-Process -FilePath 'C:\python\python.exe' -ArgumentList $args -WindowStyle Hidden -Wait -PassThru `
        -RedirectStandardOutput 'C:\results\stdout.txt' -RedirectStandardError 'C:\results\stderr.txt'
    if ($test.ExitCode -ne 0) { throw "Calendar comparison returned $($test.ExitCode)." }
    'PASS installed calendar, real Explorer mount and recovery, three interleaved groups' |
        Set-Content -LiteralPath 'C:\results\status.txt'
} catch {
    $_ | Out-String | Set-Content -LiteralPath 'C:\results\status.txt'
} finally {
    shutdown.exe /s /t 0
}
