$ErrorActionPreference = 'Stop'
try {
    if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'Expected an isolated Windows Sandbox account.' }
    $msi = Start-Process -FilePath msiexec.exe -ArgumentList '/i C:\fixture\DeskKit-x64.msi /qn /norestart /l*v C:\results\install.log' -WindowStyle Hidden -Wait -PassThru
    if ($msi.ExitCode -ne 0) { throw "MSI install returned $($msi.ExitCode)." }
    $installed = Join-Path $env:LOCALAPPDATA 'Programs\DeskKit'
    $app = Join-Path $installed 'DeskKit.exe'
    $cli = Join-Path $installed 'deskkit-cli.exe'
    Get-FileHash -LiteralPath $app, $cli | Format-List | Out-File -FilePath 'C:\results\installed-hashes.txt' -Encoding UTF8
    $args = '-X utf8 -B C:\fixture\tests\search-data-worker.py --app "{0}" --cli "{1}" --installed --pairs 2 --output C:\results\measurements.jsonl' -f $app, $cli
    $test = Start-Process -FilePath 'C:\python\python.exe' -ArgumentList $args -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput 'C:\results\stdout.txt' -RedirectStandardError 'C:\results\stderr.txt'
    if ($test.ExitCode -ne 0) { throw "Search data comparison returned $($test.ExitCode)." }
    'PASS installed four-window A/B, true hotkey, native focus, search results and recovery' | Set-Content 'C:\results\status.txt'
} catch {
    $_ | Out-String | Set-Content 'C:\results\status.txt'
} finally {
    shutdown.exe /s /t 0
}
