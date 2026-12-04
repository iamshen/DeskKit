param(
    [string]$Fixture = 'C:\fixture',
    [string]$Results = 'C:\results',
    [ValidateRange(2, [int]::MaxValue)][int]$Rounds = 3,
    [switch]$WorkingSetPages,
    [switch]$CompareSync
)

$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path -LiteralPath $Results -PathType Container)) {
    throw 'Run this script as the isolated Windows Sandbox account.'
}

try {
    $msi = Join-Path $Fixture 'DeskKit-x64.msi'
    $msiLog = Join-Path $Results 'install.log'
    $package = Start-Process -FilePath msiexec.exe -ArgumentList ('/i "{0}" /qn /norestart /l*v "{1}"' -f $msi, $msiLog) `
        -WindowStyle Hidden -Wait -PassThru
    if ($package.ExitCode -ne 0) { throw "MSI install returned $($package.ExitCode)." }

    $python = Join-Path $Fixture 'python\python.exe'
    $probe = Join-Path $Fixture 'tests\installed-desktop-performance.py'
    $output = Join-Path $Results 'measurements.jsonl'
    $arguments = '-X utf8 -B "{0}" --output "{1}" --rounds {2}' -f $probe, $output, $Rounds
    if ($WorkingSetPages) { $arguments += ' --working-set-pages' }
    if ($CompareSync) { $arguments += ' --compare-sync' }
    $runtime = Start-Process -FilePath $python -ArgumentList $arguments `
        -RedirectStandardOutput (Join-Path $Results 'stdout.txt') -RedirectStandardError (Join-Path $Results 'stderr.txt') `
        -WindowStyle Hidden -Wait -PassThru
    if ($runtime.ExitCode -ne 0) { throw "Probe returned $($runtime.ExitCode)." }
    'PASS regular MSI deployment, four simultaneous windows, normal and forced Explorer recovery' |
        Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} catch {
    $_ | Out-String | Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} finally {
    shutdown.exe /s /t 0
}
