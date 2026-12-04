param(
    [string]$Fixture = 'C:\fixture',
    [string]$Results = 'C:\results',
    [switch]$DefaultOnly,
    [switch]$MeasureRefresh
)

$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path -LiteralPath $Results -PathType Container)) {
    throw 'Run this script as the isolated Windows Sandbox account.'
}

try {
    $msi = Join-Path $Fixture 'DeskKit-x64.msi'
    $log = Join-Path $Results 'install.log'
    $installation = Start-Process -FilePath msiexec.exe -ArgumentList ('/i "{0}" /qn /norestart /l*v "{1}"' -f $msi, $log) `
        -WindowStyle Hidden -Wait -PassThru
    if ($installation.ExitCode -ne 0) { throw "MSI install returned $($installation.ExitCode)." }

    $python = Join-Path $Fixture 'python\python.exe'
    $script = Join-Path $Fixture 'tests\minimal-fence-residency.py'
    $evidence = Join-Path $Results 'measurements.jsonl'
    $arguments = '-X utf8 -B "{0}" --scope installed --output "{1}"' -f $script, $evidence
    if ($DefaultOnly) { $arguments += ' --default-only' }
    if ($MeasureRefresh) { $arguments += ' --measure-refresh' }
    $run = Start-Process -FilePath $python -ArgumentList $arguments `
        -RedirectStandardOutput (Join-Path $Results 'stdout.txt') -RedirectStandardError (Join-Path $Results 'stderr.txt') `
        -WindowStyle Hidden -Wait -PassThru
    if ($run.ExitCode -ne 0) { throw "Minimal fence probe returned $($run.ExitCode)." }
    'PASS minimal real deployment, normal and forced recovery' |
        Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} catch {
    $_ | Out-String | Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} finally {
    shutdown.exe /s /t 0
}
