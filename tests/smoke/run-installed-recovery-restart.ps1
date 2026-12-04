param(
    [string]$Fixture = 'C:\fixture',
    [string]$Results = 'C:\results',
    [Parameter(Mandatory)][ValidatePattern('^[0-9A-Fa-f]{64}$')][string]$AppSha256,
    [switch]$Diagnostic,
    [switch]$StagingBoundaries
)

$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path -LiteralPath $Results -PathType Container)) {
    throw 'Run the installed recovery test inside an isolated Windows Sandbox.'
}

try {
    $msi = Join-Path $Fixture 'DeskKit-x64.msi'
    $log = Join-Path $Results 'install.log'
    $install = Start-Process msiexec.exe -ArgumentList ('/i "{0}" /qn /norestart /l*v "{1}"' -f $msi,$log) -WindowStyle Hidden -PassThru -Wait
    if ($install.ExitCode -ne 0) { throw "MSI install returned $($install.ExitCode)." }
    $output = Join-Path $Results 'restarts.jsonl'
    $python = Join-Path $Fixture 'python\python.exe'
    $script = Join-Path $Fixture 'tests\installed-recovery-restart.py'
    $arguments = '-X utf8 -B "{0}" --output "{1}" --sha256 {2}' -f $script,$output,$AppSha256
    if ($Diagnostic) { $arguments += ' --diagnostic' }
    if ($StagingBoundaries) { $arguments += ' --staging-boundaries' }
    $test = Start-Process $python -ArgumentList $arguments -WindowStyle Hidden -PassThru -Wait -RedirectStandardOutput (Join-Path $Results 'stdout.txt') -RedirectStandardError (Join-Path $Results 'stderr.txt')
    if ($test.ExitCode -ne 0) { throw "Installed recovery test returned $($test.ExitCode)." }
    'MEASURED native startup and Explorer recovery' | Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} catch {
    $_ | Out-String | Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} finally {
    shutdown.exe /s /t 0
}
