$ErrorActionPreference = 'Stop'
try {
    if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'Expected an isolated Windows Sandbox account.' }
    $arguments = '-X utf8 -B C:\fixture\tests\compare_settings_installed.py C:\fixture\baseline.msi C:\fixture\candidate.msi --output C:\results\measurements.json'
    $test = Start-Process -FilePath 'C:\python\python.exe' -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput 'C:\results\stdout.txt' -RedirectStandardError 'C:\results\stderr.txt'
    if ($test.ExitCode -ne 0) { throw "Settings comparison returned $($test.ExitCode)." }
    'PASS paired MSI settings comparison and native desktop restoration' | Set-Content 'C:\results\status.txt'
} catch {
    $_ | Out-String | Set-Content 'C:\results\status.txt'
} finally {
    shutdown.exe /s /t 0
}
