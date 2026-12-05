$ErrorActionPreference = 'Stop'
try {
    if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'Expected an isolated Windows Sandbox account.' }
    $args = '-X utf8 -B C:\fixture\tests\clipboard-write-lock.py C:\fixture\baseline\DeskKit.exe --output C:\results\lock-evidence.jsonl'
    if (Test-Path -LiteralPath 'C:\fixture\candidate\DeskKit.exe') {
        $args += ' --candidate C:\fixture\candidate\DeskKit.exe'
    }
    $probe = Start-Process -FilePath 'C:\python\python.exe' -ArgumentList $args -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput 'C:\results\stdout.txt' -RedirectStandardError 'C:\results\stderr.txt'
    if ($probe.ExitCode -ne 0) { throw "Clipboard test returned $($probe.ExitCode)." }
    'PASS real clipboard, database write lock, original format and rollback' | Set-Content 'C:\results\status.txt'
    if (Test-Path -LiteralPath 'C:\fixture\product.zip') {
        & 'C:\fixture\note-screenshot-sandbox.ps1'
    }
} catch {
    $_ | Out-String | Set-Content 'C:\results\status.txt'
} finally {
    shutdown.exe /s /t 0
}
