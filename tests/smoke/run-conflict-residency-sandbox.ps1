param(
    [string]$Fixture = 'C:\fixture',
    [string]$Results = 'C:\results'
)

$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path -LiteralPath $Results -PathType Container)) {
    throw 'Run this script as the isolated Windows Sandbox account.'
}

try {
    $python = Join-Path $Fixture 'python\python.exe'
    $comparison = Join-Path $Fixture 'tests\compare-conflict-residency.py'
    $baseline = Join-Path $Fixture 'baseline.msi'
    $candidate = Join-Path $Fixture 'candidate.msi'
    $evidence = Join-Path $Results 'measurements.jsonl'
    $arguments = '-X utf8 -B "{0}" --scope installed --baseline "{1}" --candidate "{2}" --output "{3}"' -f $comparison, $baseline, $candidate, $evidence
    $process = Start-Process -FilePath $python -ArgumentList $arguments `
        -RedirectStandardOutput (Join-Path $Results 'stdout.txt') -RedirectStandardError (Join-Path $Results 'stderr.txt') `
        -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "Conflict residency comparison returned $($process.ExitCode)." }

    $app = Join-Path $env:LOCALAPPDATA 'Programs\DeskKit\DeskKit.exe'
    $conflicts = Join-Path $Fixture 'tests\conflicts.ps1'
    & $conflicts -DeskKitPath $app | Set-Content -LiteralPath (Join-Path $Results 'conflicts.txt')
    'PASS installed A/B, recovery and synthetic conflict recognition' |
        Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} catch {
    $_ | Out-String | Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} finally {
    shutdown.exe /s /t 0
}
