param(
    [string]$Fixture = 'C:\fixture',
    [string]$Results = 'C:\results',
    [ValidateRange(2, [int]::MaxValue)][int]$Rounds = 3,
    [switch]$WorkingSetPages,
    [switch]$IdleSeries,
    [switch]$CompareSync,
    [ValidatePattern('^[0-9a-fA-F]{64}$')][string]$ImageNoteSha256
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
    if ($ImageNoteSha256) {
        $probe = Join-Path $Fixture 'tests\installed-image-note-performance.py'
        $arguments = '-X utf8 -B "{0}" --output "{1}" --pairs {2} --sha256 {3}' -f $probe, $output, $Rounds, $ImageNoteSha256
    } else {
        if ($WorkingSetPages) { $arguments += ' --working-set-pages' }
        if ($IdleSeries) { $arguments += ' --idle-series' }
        if ($CompareSync) { $arguments += ' --compare-sync' }
    }
    $runtime = Start-Process -FilePath $python -ArgumentList $arguments `
        -RedirectStandardOutput (Join-Path $Results 'stdout.txt') -RedirectStandardError (Join-Path $Results 'stderr.txt') `
        -WindowStyle Hidden -Wait -PassThru
    if ($runtime.ExitCode -ne 0) { throw "Probe returned $($runtime.ExitCode)." }
    $status = if ($ImageNoteSha256) {
        'MEASURED installed four-window samples with PNG and text variants; see raw thresholds'
    } else {
        'PASS regular MSI deployment, four simultaneous windows, normal and forced Explorer recovery'
    }
    $status | Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} catch {
    $_ | Out-String | Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} finally {
    shutdown.exe /s /t 0
}
