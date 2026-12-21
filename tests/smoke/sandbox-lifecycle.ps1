$ErrorActionPreference = 'Stop'
$runner = Join-Path $PSScriptRoot '../../scripts/run-sandbox.ps1'
$fixture = Join-Path $env:TEMP ("DeskKit-test-" + [guid]::NewGuid() + ".wsb")
'<Configuration><Networking>Disable</Networking><ClipboardRedirection>Disable</ClipboardRedirection></Configuration>' | Set-Content $fixture
try {
    & $runner $fixture -CheckOnly
    if ([DeskKitSandboxDialogs]::ActionFor('Windows 沙盒正在关闭并将关闭。',2,'确定') -ne 2 -or
        [DeskKitSandboxDialogs]::ActionFor('与沙盒的连接已丢失。是否要提交有关此问题的反馈?',7,'否(&N)') -ne 7 -or
        [DeskKitSandboxDialogs]::ActionFor('未知',2,'确定') -ne 0 -or
        [DeskKitSandboxDialogs]::ActionFor('Windows 沙盒正在关闭并将关闭。',6,'是(&Y)') -ne 0) { throw 'Unexpected dialog action' }
    'PASS known and unknown dialogs'
    $new=$false
    $gate = [Threading.Mutex]::new($true,'Global\DeskKit_Sandbox_Run',[ref]$new)
    try {
        if (!$new) { throw 'Another test holds the lock' }
        $log = & pwsh -NoProfile -File $runner -Configuration $fixture -CheckOnly 2>&1
        if (!$LASTEXITCODE -or "$log" -notmatch 'holds the lock') { throw "Lock check failed $log" }
    } finally { if ($new) { $gate.ReleaseMutex() }; $gate.Dispose() }
    'PASS second process blocked'
    function Start-Process {
        $counts.starts++
        [pscustomobject]@{Id=40000001;HasExited=$true;ExitCode=0}
    }
    function Get-CimInstance {
        $counts.poll++
        if ($counts.poll -le $sequence.Count -and $null -ne $sequence[$counts.poll-1]) { $sequence[$counts.poll-1] }
    }
    $client = [pscustomobject]@{Name='WindowsSandboxClient.exe';ProcessId=40000002;ParentProcessId=40000001;CreationDate=(Get-Date).AddSeconds(5)}
    $other = [pscustomobject]@{Name='WindowsSandboxClient.exe';ProcessId=40000003;ParentProcessId=123;CreationDate=(Get-Date).AddSeconds(5)}
    foreach ($case in @(
        @{rows=@($client);starts=0;error='already present'},
        @{rows=@($null,$other);starts=1;error='Unexpected sandbox'},
        @{rows=@($null,$client,$client,$null);starts=1;error=''},
        @{rows=@($null,$null);starts=1;error='failed or disconnected'}
    )) {
        $counts = @{starts=0;poll=0}
        $sequence=$case.rows
        $failure=''
        try { & $runner $fixture } catch { $failure=$_.Exception.Message }
        if ($counts.starts -ne $case.starts -or $counts.poll -ne $sequence.Count -or
            ($case.error -and $failure -notmatch $case.error) -or (!$case.error -and $failure)) { throw "Policy failed $failure" }
        "PASS starts=$($counts.starts) polls=$($counts.poll) $failure"
    }
} finally { Remove-Item -LiteralPath $fixture }
