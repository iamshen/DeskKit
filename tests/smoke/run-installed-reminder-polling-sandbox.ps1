param([string]$Fixture = 'C:\fixture', [string]$Results = 'C:\results', [switch]$VerifyTimers, [switch]$TimersOnly)
$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path -LiteralPath $Results -PathType Container)) {
    throw 'Run this script as the isolated Windows Sandbox account.'
}
try {
    $msi = Join-Path $Fixture 'DeskKit-x64.msi'
    $install = Start-Process -FilePath msiexec.exe -ArgumentList ('/i "{0}" /qn /norestart /l*v "{1}"' -f $msi, (Join-Path $Results 'install.log')) `
        -WindowStyle Hidden -Wait -PassThru
    if ($install.ExitCode -ne 0) { throw "MSI install returned $($install.ExitCode)." }
    $python = Join-Path $Fixture 'python\python.exe'
    if (!$TimersOnly) {
        $script = Join-Path $Fixture 'tests\installed-reminder-polling.py'
        $measurement = Join-Path $Results 'measurements.jsonl'
        $probe = Start-Process -FilePath $python -ArgumentList ('-X utf8 -B "{0}" --output "{1}"' -f $script, $measurement) `
            -RedirectStandardOutput (Join-Path $Results 'stdout.txt') -RedirectStandardError (Join-Path $Results 'stderr.txt') `
            -WindowStyle Hidden -Wait -PassThru
        if ($probe.ExitCode -ne 0) { throw "Reminder polling measurement returned $($probe.ExitCode)." }
    }
    if ($VerifyTimers -or $TimersOnly) {
        $timers = Join-Path $Fixture 'tests\reminder-source-wake.py'
        $out = Join-Path $Results 'wake.json'
        $verification = Start-Process -FilePath $python -ArgumentList ('-X utf8 -B "{0}" --output "{1}"' -f $timers, $out) `
            -RedirectStandardOutput (Join-Path $Results 'wake.stdout.txt') -RedirectStandardError (Join-Path $Results 'wake.stderr.txt') `
            -WindowStyle Hidden -Wait -PassThru
        if ($verification.ExitCode -ne 0) { throw "Reminder timer verification returned $($verification.ExitCode)." }
    }
    'PASS actual MSI reminder verification'  | Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} catch {
    $_ | Out-String | Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} finally {
    shutdown.exe /s /t 0
}
