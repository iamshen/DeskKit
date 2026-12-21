param([string]$Fixture='C:\fixture',[string]$Results='C:\results')
$ErrorActionPreference='Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'Guest only' }
function Check-Widget([string]$name, [string]$arguments) {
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
    "$name $arguments exit $($process.ExitCode)",$stdout.Result,$stderr.Result | Add-Content "$Results\widget-results.txt" -Encoding utf8
    if ($process.ExitCode -ne 0) { throw "$name failed" }
}
try {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory("$Fixture\widgets.zip",'C:\payload')
    $app='C:\payload\DeskKit.exe'
    try { Check-Widget calendar-desktop-style "--app $app --png C:\results\calendar.png" } catch { $_ | Out-String | Add-Content "$Results\widget-errors.txt" }
    try { Check-Widget note-layer '--package C:\payload' } catch { $_ | Out-String | Add-Content "$Results\widget-errors.txt" }
    try { Check-Widget widget-panel-window '--package C:\payload' } catch { $_ | Out-String | Add-Content "$Results\widget-errors.txt" }
    try { Check-Widget widget-panel-window '--package C:\payload --calendar' } catch { $_ | Out-String | Add-Content "$Results\widget-errors.txt" }
    foreach ($project in 'DeskKit.App','DeskKit.Cli') {
        $folder="C:\src\$project\bin\Release\net11.0-windows\win-x64\publish"
        New-Item -ItemType Directory -Path $folder -Force | Out-Null
        Copy-Item C:\payload\* $folder
    }
    try { Check-Widget calendar-views "--app $app --cli C:\payload\deskkit-cli.exe" } catch { $_ | Out-String | Add-Content "$Results\widget-errors.txt" }
    foreach ($test in 'calendar-holidays','calendar-reminders','todo-storage','todo-reminders','widget-reminder-sound','note-image-export','note-recycle','widget-sync-live') {
        try { Check-Widget $test '' } catch { $_ | Out-String | Add-Content "$Results\widget-errors.txt" }
    }
    try { Check-Widget note-image-export '--markdown' } catch { $_ | Out-String | Add-Content "$Results\widget-errors.txt" }
    & "$Fixture\display.ps1" -Exe $app | Out-File "$Results\display.txt" -Encoding utf8
    if(Test-Path "$Results\widget-errors.txt"){ throw "Widget checks failed" }
    'PASS' | Set-Content "$Results\widget-status.txt"
} catch {
    $_ | Out-String | Set-Content "$Results\widget-status.txt"
} finally {
    shutdown.exe /s /t 0
}
