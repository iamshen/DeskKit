if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'Sandbox only' }
try {
 & C:\python\python.exe -B -X utf8 C:\fixture\tests\search-process-residency-sandbox.py --app C:\fixture\app\DeskKit.exe --cli C:\fixture\app\deskkit-cli.exe --output C:\results\rows.jsonl --pairs 2 1>C:\results\stdout.txt 2>C:\results\stderr.txt
 $LASTEXITCODE | Set-Content C:\results\status.txt
} finally { shutdown.exe /s /t 0 }
