$ErrorActionPreference = 'Stop'
try {
    if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'Expected the Sandbox user.' }
    $args = '-X utf8 -B C:\fixture\tests\widget-theme-notification.py --app C:\fixture\binaries\DeskKit.exe --cli C:\fixture\binaries\deskkit-cli.exe --output C:\results\colors.json --diagnostics'
    $test = Start-Process -FilePath 'C:\python\python.exe' -ArgumentList $args -WindowStyle Hidden -Wait -PassThru `
        -RedirectStandardOutput 'C:\results\stdout.txt' -RedirectStandardError 'C:\results\stderr.txt'
    if ($test.ExitCode -ne 0) { throw "Widget theme returned $($test.ExitCode)." }
    'PASS embedded calendar and to-do colors, focus, MSAA and Explorer recovery' | Set-Content 'C:\results\status.txt'
} catch {
    $_ | Out-String | Set-Content 'C:\results\status.txt'
} finally {
    shutdown.exe /s /t 0
}
