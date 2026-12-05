$ErrorActionPreference = 'Stop'
try {
    if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'Expected an isolated Windows Sandbox account.' }
    $args = '-X utf8 -B C:\fixture\tests\compare_installed_trigram.py C:\fixture\baseline.msi C:\fixture\candidate.msi --output C:\results\measurements.json'
    $probe = Start-Process -FilePath 'C:\python\python.exe' -ArgumentList $args -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput 'C:\results\stdout.txt' -RedirectStandardError 'C:\results\stderr.txt'
    if ($probe.ExitCode -ne 0) { throw "Trigram experiment returned $($probe.ExitCode)." }
    'PASS installed physical Alt+X and Explorer restoration' | Set-Content 'C:\results\status.txt'
} catch {
    $_ | Out-String | Set-Content 'C:\results\status.txt'
} finally {
    shutdown.exe /s /t 0
}
