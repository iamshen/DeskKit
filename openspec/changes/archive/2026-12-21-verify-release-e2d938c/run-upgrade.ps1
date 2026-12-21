param([string]$Fixture = 'C:\fixture', [string]$Results = 'C:\results')

$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path -LiteralPath $Results -PathType Container)) {
    throw 'Run this script as the isolated Windows Sandbox account.'
}

function Install([string]$Name, [string]$Stage) {
    $package = Join-Path $Fixture $Name
    $log = Join-Path $Results "$Stage-msi.log"
    $arguments = '/i "{0}" /qn /norestart /l*v "{1}"' -f $package, $log
    $process = Start-Process msiexec.exe -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "$Stage MSI returned $($process.ExitCode)" }
}

function Probe([string]$Stage) {
    $python = Join-Path $Fixture 'python\python.exe'
    $script = Join-Path $Fixture 'tests\verify-upgrade.py'
    $hash = (Get-Content -LiteralPath (Join-Path $Fixture "$Stage-app-sha256.txt")).Trim()
    $arguments = '-X utf8 -B "{0}" {1} --sha256 {2} --results "{3}"' -f $script, $Stage, $hash, $Results
    $options = @{
        FilePath = $python
        ArgumentList = $arguments
        WindowStyle = 'Hidden'
        Wait = $true
        PassThru = $true
        RedirectStandardOutput = Join-Path $Results "$Stage-stdout.txt"
        RedirectStandardError = Join-Path $Results "$Stage-stderr.txt"
    }
    $process = Start-Process @options
    if ($process.ExitCode -ne 0) { throw "$Stage probe returned $($process.ExitCode)" }
}

try {
    Install 'DeskKit-previous-x64.msi' 'before'
    Probe 'before'
    Install 'DeskKit-x64.msi' 'after'
    Probe 'after'
    'PASS actual 1.0.14 to 1.0.15 upgrade, persisted data, same shortcut and native windows' |
        Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} catch {
    $_ | Out-String | Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} finally {
    for ($attempt=0; $attempt -lt 120; $attempt++) {
        if (Test-Path C:\results\confirmed.txt) { break }
        Start-Sleep -Milliseconds 500
    }
    shutdown.exe /s /t 0
}
