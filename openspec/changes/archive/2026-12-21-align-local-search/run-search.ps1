param([string]$Fixture='C:\fixture',[string]$Results='C:\results')
$ErrorActionPreference='Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'Guest only' }
function Check-Search([string]$name, [string]$arguments) {
    $info=[Diagnostics.ProcessStartInfo]::new("$Fixture\python\python.exe","-X utf8 -B $Fixture\tests\$name.py $arguments")
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.RedirectStandardOutput=$info.RedirectStandardError=$true
    $info.StandardOutputEncoding=$info.StandardErrorEncoding=[Text.Encoding]::UTF8
    $process=[Diagnostics.Process]::Start($info)
    $stdout=$process.StandardOutput.ReadToEndAsync()
    $stderr=$process.StandardError.ReadToEndAsync()
    if (!$process.WaitForExit(90000)) { throw "$name timeout" }
    if (!$stdout.Wait(3000) -or !$stderr.Wait(3000)) { throw "$name handles still open" }
    "$name $arguments exit $($process.ExitCode)",$stdout.Result,$stderr.Result | Add-Content "$Results\search.log" -Encoding utf8
    if ($process.ExitCode -ne 0) { throw "$name failed" }
}
try {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory("$Fixture\new.zip",'C:\payload')
    $app='C:\payload\DeskKit.exe'
    $env:DESKKIT_SEARCH_SHOTS=$Results
    Check-Search quick-search "--published-app $app --recent --apps"
    Check-Search quick-search "--published-app $app --files --fallback"
    Check-Search quick-search "--published-app $app --files --timeout"
    Check-Search search-sync-index "--app $app --cli C:\payload\deskkit-cli.exe"
    Check-Search search-hotkey $app
    Check-Search search-dismiss-sandbox 'C:\payload'
    'PASS' | Set-Content "$Results\search-status.txt"
} catch {
    $_ | Out-String | Set-Content "$Results\search-status.txt"
} finally {
    shutdown.exe /s /t 0
}
