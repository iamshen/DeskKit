$ErrorActionPreference='Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'Run only in Windows Sandbox' }
try {
    $env:PYTHONPATH='C:\fixture\tests'
    $run=Start-Process 'C:\fixture\python\python.exe' -ArgumentList @('-X','utf8','-B','C:\fixture\tests\installed-calendar-pairs.py','--fixtures','C:\fixture','--out','C:\results\installed.jsonl') -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput C:\results\stdout.txt -RedirectStandardError C:\results\stderr.txt
    if ($run.ExitCode -ne 0) { throw "Probe exit $($run.ExitCode)" }
    'COMPLETE' | Set-Content C:\results\status.txt
}
catch { $_ | Out-String | Set-Content C:\results\status.txt }
finally { shutdown.exe /s /t 0 }
