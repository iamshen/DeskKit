if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'Sandbox only' }
try {
 Copy-Item C:\fixture\app C:\LocalApp -Recurse -ErrorAction Stop
 & C:\python\python.exe -B -X utf8 C:\fixture\tests\search-process-residency-sandbox.py --app C:\LocalApp\DeskKit.exe --cli C:\LocalApp\deskkit-cli.exe --output C:\results\rows.jsonl --pairs 1 1>C:\results\stdout.txt 2>C:\results\stderr.txt
 $LASTEXITCODE | Set-Content C:\results\status.txt
} finally { shutdown.exe /s /t 0 }
