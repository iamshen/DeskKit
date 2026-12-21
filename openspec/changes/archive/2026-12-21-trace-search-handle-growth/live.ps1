# Sample live threads shortly after each observed query.
param([string]$OutputDirectory)
$trend = Join-Path $OutputDirectory 'trend.jsonl'
$trace = Join-Path $OutputDirectory 'live.csv'
$last = ''
$deadline = (Get-Date).AddMinutes(6)
while ((Get-Date) -lt $deadline) {
    $row = Get-Content $trend -Tail 1 | ConvertFrom-Json | Select-Object -Last 1
    if ($row.mode -eq 'local' -and $row.idle -eq 10) { break }
    $key = "$($row.mode)-$($row.cycle)-$($row.idle)"
    if ($key -ne $last) {
        $last = $key
        $preview = Get-CimInstance Win32_Process -Filter "Name='DeskKit.exe'" |
            Where-Object { $_.CommandLine -match '--preview-quick-search .*DeskKit-Recent-trend-' }
        if ($preview) {
            [pscustomobject]@{
                Mode=$row.mode
                Cycle=$row.cycle
                Idle=$row.idle
                Pid=$preview.ProcessId
                Live=$preview.ThreadCount
                ThreadHandles=$row.types.Thread
            } | Export-Csv $trace -Append
        }
    }
    Start-Sleep -Milliseconds 100
}
