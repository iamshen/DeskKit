$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'Run only in Windows Sandbox' }
try {
    $package = Start-Process msiexec.exe -ArgumentList '/i "C:\fixture\DeskKit-x64.msi" /qn /norestart /l*v "C:\results\install.log"' -WindowStyle Hidden -Wait -PassThru
    $package.ExitCode | Set-Content C:\results\guest-install-exit.txt
    if ($package.ExitCode -ne 0) { throw "MSI install exit $($package.ExitCode)" }
    $env:PYTHONPATH = 'C:\fixture\tests'
    $expected = (Get-Content C:\fixture\app-sha.txt -Raw).Trim()
    $configured = if (Test-Path C:\fixture\product-run.flag) { @('--product') } else { @() }
    $run = Start-Process 'C:\fixture\python\python.exe' -ArgumentList (@('-X','utf8','-B','C:\fixture\tests\installed-note-async-decode.py','--out','C:\results\installed.jsonl','--sha256',$expected)+$configured) -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput C:\results\stdout.txt -RedirectStandardError C:\results\stderr.txt
    if ($run.ExitCode -ne 0) { throw "Installed probe exit $($run.ExitCode)" }
    'COMPLETE: see installed.jsonl for per-arm startup, refresh and working set thresholds' | Set-Content C:\results\status.txt
}
catch { $_ | Out-String | Set-Content C:\results\status.txt }
finally { shutdown.exe /s /t 0 }
