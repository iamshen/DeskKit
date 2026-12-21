if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'Sandbox only' }
Copy-Item C:\fixture\app C:\app -Recurse
& C:\python\python.exe -u C:\fixture\tests\menu-lifetime.py *> C:\results\stdout.txt
$LASTEXITCODE | Set-Content C:\results\status.txt
Start-Sleep 2
shutdown /s /t 0
