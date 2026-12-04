param(
    [string]$App = "$PSScriptRoot/../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe",
    [string]$Cli = "$PSScriptRoot/../../src/DeskKit.Cli/bin/Release/net11.0-windows/win-x64/publish/deskkit-cli.exe",
    [switch]$ProtocolOnly
)

$ErrorActionPreference = 'Stop'
$cliPath = (Resolve-Path -LiteralPath $Cli).Path
$sessionId = [Diagnostics.Process]::GetCurrentProcess().SessionId
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
try {
    $userSid = $identity.User
}
finally {
    $identity.Dispose()
}
$pipeName = "DeskKit.Host.$($userSid.Value).$sessionId"

function Start-Ping {
    $startup = [Diagnostics.ProcessStartInfo]::new($cliPath, '--ping-host')
    $startup.UseShellExecute = $false
    $startup.CreateNoWindow = $true
    $startup.RedirectStandardOutput = $true
    $startup.RedirectStandardError = $true
    $startup.StandardOutputEncoding = [Text.Encoding]::UTF8
    return [Diagnostics.Process]::Start($startup)
}

function Read-Ping($Process, [int]$ExpectedCode, [string]$Scenario) {
    if (!$Process.WaitForExit(5000)) {
        throw "$Scenario did not return within 5 seconds."
    }
    $payload = $Process.StandardOutput.ReadToEnd().Trim()
    if ($Process.ExitCode -ne $ExpectedCode) {
        throw "$Scenario expected exit $ExpectedCode, got $($Process.ExitCode). $payload $($Process.StandardError.ReadToEnd())"
    }
    Write-Host "$Scenario exit=$ExpectedCode $payload"
    return $payload
}

function Close-TestProcess($Process) {
    if (!$Process.HasExited) {
        $Process.Kill()
        $Process.WaitForExit()
    }
    $Process.Dispose()
}

function Test-Reply([string]$Scenario, [int]$ExpectedCode, [string]$Reply, [switch]$WithholdReply) {
    $acl = [IO.Pipes.PipeSecurity]::new()
    $acl.SetOwner($userSid)
    $acl.AddAccessRule([IO.Pipes.PipeAccessRule]::new($userSid, 'FullControl', 'Allow'))
    $options = [IO.Pipes.PipeOptions]::Asynchronous -bor [IO.Pipes.PipeOptions]::FirstPipeInstance
    $server = [IO.Pipes.NamedPipeServerStreamAcl]::Create($pipeName, 'InOut', 1, 'Byte', $options, 0, 0, $acl)
    try {
        $connection = $server.WaitForConnectionAsync()
        $ping = Start-Ping
        try {
            if (!$connection.Wait(3000)) {
                throw "$Scenario did not establish the pipe connection."
            }
            $reader = [IO.StreamReader]::new($server, [Text.Encoding]::UTF8, $false, 1024, $true)
            try {
                $request = $reader.ReadLineAsync()
                if (!$request.Wait(3000) -or $request.Result -cne 'PING 1') {
                    throw "$Scenario did not receive PING 1."
                }
                if (!$WithholdReply) {
                    $bytes = [Text.Encoding]::UTF8.GetBytes($Reply + "`n")
                    $server.Write($bytes, 0, $bytes.Length)
                }
                $null = Read-Ping $ping $ExpectedCode $Scenario
            }
            finally {
                $reader.Dispose()
            }
        }
        finally {
            Close-TestProcess $ping
        }
    }
    finally {
        $server.Dispose()
    }
}

$offline = Start-Ping
try {
    $null = Read-Ping $offline 2 'OFFLINE'
}
finally {
    Close-TestProcess $offline
}

Test-Reply 'FIXTURE_HEALTHY' 0 '{"version":1,"hwnd":"0x1234","parentClass":"Progman","isWindow":true,"bottomLayer":true}'
Test-Reply 'WRONG_LAYER' 3 '{"version":1,"hwnd":"0x1234","parentClass":"Progman","isWindow":true,"bottomLayer":false}'
Test-Reply 'INVALID_WINDOW' 3 '{"version":1,"hwnd":"0x0","parentClass":"","isWindow":false,"bottomLayer":false}'
Test-Reply 'INVALID_JSON' 3 '{'
Test-Reply 'MISSING_FIELD' 3 '{"version":1,"hwnd":"0x1234","parentClass":"Progman","isWindow":true}'
Test-Reply 'TIMEOUT' 2 '' -WithholdReply

if ($ProtocolOnly) {
    return
}

Add-Type @'
using System.Runtime.InteropServices;
public static class PingWindowCheck {
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("user32.dll")] public static extern bool PostMessageW(nint hwnd, uint message, nint wParam, nint lParam);
}
'@

$appPath = (Resolve-Path -LiteralPath $App).Path
$primary = Start-Process -FilePath $appPath -WindowStyle Hidden -PassThru
try {
    $ping = Start-Ping
    try {
        $payload = Read-Ping $ping 0 'LIVE_HOST'
    }
    finally {
        Close-TestProcess $ping
    }
    $status = $payload | ConvertFrom-Json
    $hwnd = [IntPtr]([Convert]::ToInt64($status.hwnd.Substring(2), 16))
    $owner = [uint32]0
    if ([PingWindowCheck]::GetWindowThreadProcessId($hwnd, [ref]$owner) -eq 0 -or $owner -ne $primary.Id) {
        throw "The live reply handle $hwnd does not belong to DeskKit PID $($primary.Id)."
    }

    $duplicate = Start-Process -FilePath $appPath -WindowStyle Hidden -PassThru
    try {
        if (!$duplicate.WaitForExit(5000) -or $duplicate.ExitCode -ne 0 -or $primary.HasExited) {
            throw 'The duplicate launch did not activate the live host and exit.'
        }
        Write-Output "ACTIVATE primary=$($primary.Id) secondary=$($duplicate.Id) exit=0"
    }
    finally {
        Close-TestProcess $duplicate
    }

    if (![PingWindowCheck]::PostMessageW($hwnd, 16, 0, 0) -or !$primary.WaitForExit(5000) -or $primary.ExitCode -ne 0) {
        throw 'The live host could not close normally.'
    }
}
finally {
    Close-TestProcess $primary
}

$offline = Start-Ping
try {
    $null = Read-Ping $offline 2 'OFFLINE_AFTER_CLOSE'
}
finally {
    Close-TestProcess $offline
}
