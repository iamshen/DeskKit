param(
    [string]$Fixture = 'C:\fixture',
    [string]$Results = 'C:\results',
    [ValidateRange(2, [int]::MaxValue)][int]$Pairs = 3
)

$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path -LiteralPath $Results -PathType Container)) {
    throw 'Run this script as the isolated Windows Sandbox account.'
}

try {
    $python = Join-Path $Fixture 'python\python.exe'
    $probe = Join-Path $Fixture 'tests\paired-installed-desktop.py'
    $baseline = Join-Path $Fixture 'baseline.msi'
    $candidate = Join-Path $Fixture 'candidate.msi'
    $metadata = Join-Path $Fixture 'payloads.json'
    $output = Join-Path $Results 'measurements.jsonl'
    $arguments = '-X utf8 -B "{0}" --baseline "{1}" --candidate "{2}" --metadata "{3}" --output "{4}" --pairs {5}' -f $probe, $baseline, $candidate, $metadata, $output, $Pairs
    $runtime = Start-Process -FilePath $python -ArgumentList $arguments -RedirectStandardOutput (Join-Path $Results 'stdout.txt') -RedirectStandardError (Join-Path $Results 'stderr.txt') -WindowStyle Hidden -Wait -PassThru
    if ($runtime.ExitCode -ne 0) { throw "Paired MSI probe returned $($runtime.ExitCode)." }
    'PASS paired MSI installs, real four-window working set, pixel refresh and Explorer recovery' |
        Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} catch {
    $_ | Out-String | Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} finally {
    shutdown.exe /s /t 0
}
