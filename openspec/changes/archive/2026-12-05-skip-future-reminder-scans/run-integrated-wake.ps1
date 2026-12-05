$ErrorActionPreference = 'Stop'
try {
    $msi = Start-Process msiexec.exe -ArgumentList '/i C:\fixture\integrated.msi /qn /norestart' -WindowStyle Hidden -Wait -PassThru
    if ($msi.ExitCode -ne 0) { throw "Integrated MSI returned $($msi.ExitCode)" }
    $p = Start-Process C:\fixture\python\python.exe -ArgumentList '-X utf8 -B C:\fixture\tests\reminder-source-wake.py --output C:\results\reminder-wake.json' -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput C:\results\stdout.txt -RedirectStandardError C:\results\stderr.txt
    "exit $($p.ExitCode)" | Set-Content C:\results\status.txt
} catch { $_ | Out-String | Set-Content C:\results\status.txt }
finally { shutdown.exe /s /t 0 }
