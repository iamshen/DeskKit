param([string]$Fixture = 'C:\fixture', [string]$Results = 'C:\results', [switch]$SearchOnly)
$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path -LiteralPath $Results -PathType Container)) {
    throw 'Run this script as the isolated Windows Sandbox account.'
}

try {
    $msi = Join-Path $Fixture 'DeskKit-x64.msi'
    $package = Start-Process -FilePath msiexec.exe -ArgumentList ('/i "{0}" /qn /norestart /l*v "{1}"' -f $msi, (Join-Path $Results 'install.log')) `
        -WindowStyle Hidden -Wait -PassThru
    if ($package.ExitCode -ne 0) { throw "MSI install returned $($package.ExitCode)." }

    $python = Join-Path $Fixture 'python\python.exe'
    $script = Join-Path $Fixture 'tests\installed-input-focus-pages.py'
    $output = Join-Path $Results 'measurements.jsonl'
    $arguments = '-X utf8 -B "{0}" --output "{1}"' -f $script, $output
    if ($SearchOnly) { $arguments += ' --only search_first' }
    $process = Start-Process -FilePath $python -ArgumentList $arguments `
        -RedirectStandardOutput (Join-Path $Results 'stdout.txt') -RedirectStandardError (Join-Path $Results 'stderr.txt') `
        -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "Installed input focus probe returned $($process.ExitCode)." }
    'PASS installed real focus, input, blur, close and normal/forced Explorer recovery' |
        Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} catch {
    $_ | Out-String | Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} finally {
    shutdown.exe /s /t 0
}
