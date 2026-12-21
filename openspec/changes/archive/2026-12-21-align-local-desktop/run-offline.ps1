param([string]$Fixture = 'C:\fixture', [string]$Results = 'C:\results')

$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path -LiteralPath $Results -PathType Container)) {
    throw 'Run only in the isolated Windows Sandbox account.'
}
function Installer([string]$Action, [string]$Name, [string]$Stage) {
    $package = Join-Path $Fixture $Name
    $log = Join-Path $Results "$Stage-msi.log"
    $arguments = '{0} "{1}" /qn /norestart /l*v "{2}"' -f $Action, $package, $log
    $info = [Diagnostics.ProcessStartInfo]::new("msiexec.exe", $arguments)
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $process = [Diagnostics.Process]::Start($info)
    if (!$process.WaitForExit(120000)) { throw "$Stage MSI timed out" }
    if ($process.ExitCode -ne 0) { throw "$Stage MSI returned $($process.ExitCode)" }
}
function Probe([string]$Phase) {
    $python = Join-Path $Fixture 'python\python.exe'
    $script = Join-Path $Fixture 'tests\verify-offline.py'
    $arguments = '-X utf8 -B "{0}" {1} --fixture "{2}" --results "{3}"' -f $script,$Phase,$Fixture,$Results
    $info = [Diagnostics.ProcessStartInfo]::new($python, $arguments)
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $info.StandardOutputEncoding = $info.StandardErrorEncoding = [Text.Encoding]::UTF8
    $process = [Diagnostics.Process]::Start($info)
    $stdout = $process.StandardOutput.ReadToEndAsync()
    $stderr = $process.StandardError.ReadToEndAsync()
    if (!$process.WaitForExit(150000)) { throw "$Phase probe timed out" }
    if (!$stdout.Wait(3000) -or !$stderr.Wait(3000)) { throw "$Phase output handles still open" }
    $stdout.Result | Set-Content (Join-Path $Results "$Phase-out.txt") -Encoding UTF8
    $stderr.Result | Set-Content (Join-Path $Results "$Phase-err.txt") -Encoding UTF8
    if ($process.ExitCode -ne 0) { throw "$Phase probe returned $($process.ExitCode)" }
}
try {
    # WSB disables networking and clipboard redirection. Record guest routing as a second check.
    $routes = @(Get-NetRoute -ErrorAction Stop | Where-Object { $_.DestinationPrefix -in '0.0.0.0/0','::/0' })
    $routes | Format-List | Out-String | Set-Content -LiteralPath (Join-Path $Results 'default-routes.txt')
    if ($routes.Count -ne 0) { throw 'Guest has a network default route.' }
    whoami /all | Set-Content -LiteralPath (Join-Path $Results 'account.txt')
    Get-ComputerInfo -Property WindowsProductName,OsVersion,OsBuildNumber | Out-String |
        Set-Content -LiteralPath (Join-Path $Results 'environment.txt')
    Probe 'initialize'
    Installer '/i' 'new.msi' 'fresh'
    Probe 'fresh-installed'
    Installer '/x' 'new.msi' 'uninstall-fresh'
    $data = Join-Path $env:APPDATA 'DeskKit'
    $cache = Join-Path $env:LOCALAPPDATA 'DeskKit'
    if (Test-Path -LiteralPath $data) { Move-Item -LiteralPath $data -Destination (Join-Path $env:APPDATA 'DeskKit-fresh') }
    if (Test-Path -LiteralPath $cache) { Move-Item -LiteralPath $cache -Destination (Join-Path $env:LOCALAPPDATA 'DeskKit-fresh') }
    Probe 'fresh-portable'
    Installer '/i' 'old.msi' 'old'
    Probe 'old-installed'
    Installer '/i' 'new.msi' 'upgrade'
    Probe 'new-installed'
    Probe 'old-portable'
    Probe 'new-portable'
    Probe 'performance-summary'
    'PASS isolated fresh and upgraded MSI and portable application, offline data and icon recovery' |
        Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} catch {
    $_ | Out-String | Set-Content -LiteralPath (Join-Path $Results 'status.txt')
} finally {
    # Host copies mapped results before acknowledging receipt. A completed result
    # alone never releases the next Sandbox.
    for ($i=0; $i -lt 120; $i++) {
        if (Test-Path -LiteralPath (Join-Path $Results 'confirmed.txt')) { break }
        Start-Sleep -Milliseconds 500
    }
    shutdown.exe /s /t 0
}
