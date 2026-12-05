param(
    [string]$Fixture = 'C:\fixture',
    [string]$Results = 'C:\results',
    [ValidateRange(0,10)][int]$Pairs = 3,
    [switch]$Diagnostic,
    [switch]$Compare,
    [switch]$Reverse,
    [switch]$BothProfiles,
    [switch]$Boundaries
)

$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path -LiteralPath $Results -PathType Container)) {
    throw 'Use an isolated Windows Sandbox for installed startup.'
}

try {
    $python = Join-Path $Fixture 'python\python.exe'
    $script = Join-Path $Fixture 'tests\installed-missing-startup.py'
    $baseline = Join-Path $Fixture 'baseline.msi'
    $candidate = Join-Path $Fixture 'candidate.msi'
    $output = Join-Path $Results 'measurements.jsonl'
    $arguments = '-X utf8 -B "{0}" --output "{1}" --baseline "{2}" --pairs {3}' -f $script,$output,$baseline,$Pairs
    if ($Diagnostic) { $arguments += ' --diagnostic' }
    if ($Compare) { $arguments += (' --candidate "{0}"' -f $candidate) }
    if ($Reverse) { $arguments += ' --reverse' }
    if ($BothProfiles) { $arguments += ' --both-profiles' }
    if ($Boundaries) { $arguments += ' --boundaries' }
    $test = Start-Process $python -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait -RedirectStandardOutput (Join-Path $Results 'stdout.txt') -RedirectStandardError (Join-Path $Results 'stderr.txt')
    if ($test.ExitCode -ne 0) { throw "Installed startup test returned $($test.ExitCode)." }
    'MEASURED installed startup defaults and Explorer restoration' | Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} catch {
    $_ | Out-String | Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} finally {
    shutdown.exe /s /t 0
}
