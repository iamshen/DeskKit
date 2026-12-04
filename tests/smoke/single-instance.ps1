param(
    [string]$Executable = (Join-Path $PSScriptRoot '../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe')
)

$ErrorActionPreference = 'Stop'
$executablePath = (Resolve-Path -LiteralPath $Executable).Path
$mutexName = 'Global\DeskKit_SingleInstance'
$sessionId = [Diagnostics.Process]::GetCurrentProcess().SessionId
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$userSid = $identity.User.Value
$pipeName = "DeskKit.Host.$userSid.$sessionId"
$identity.Dispose()

function Assert-LaunchExitCode([int]$ExpectedCode) {
    $process = Start-Process -FilePath $executablePath -WindowStyle Hidden -PassThru
    try {
        if (!$process.WaitForExit(5000)) {
            throw "DeskKit PID $($process.Id) did not exit after duplicate launch."
        }
        if ($process.ExitCode -ne $ExpectedCode) {
            throw "Expected exit $ExpectedCode, got $($process.ExitCode) for PID $($process.Id)."
        }
        return $process.Id
    }
    finally {
        if (!$process.HasExited) {
            $process.Kill()
            $process.WaitForExit()
        }
        $process.Dispose()
    }
}

$created = $false
$blocker = [Threading.Mutex]::new($true, $mutexName, [ref]$created)
try {
    if (!$created) {
        throw 'An existing DeskKit instance holds the mutex. Close it before running this smoke test.'
    }
    $blockedPid = Assert-LaunchExitCode 2
    Write-Output "NO_ENDPOINT secondary=$blockedPid exit=2"
}
finally {
    if ($created) {
        $blocker.ReleaseMutex()
    }
    $blocker.Dispose()
}

$primary = Start-Process -FilePath $executablePath -WindowStyle Hidden -PassThru
try {
    $client = [IO.Pipes.NamedPipeClientStream]::new('.', $pipeName, [IO.Pipes.PipeDirection]::InOut, [IO.Pipes.PipeOptions]::Asynchronous)
    try {
        $client.Connect(3000)
        $acl = [IO.Pipes.PipesAclExtensions]::GetAccessControl($client)
        $owner = $acl.GetOwner([Security.Principal.SecurityIdentifier])
        $allowed = @($acl.GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier]) |
            Where-Object AccessControlType -EQ Allow)
        if ($owner.Value -ne $userSid -or $allowed.Count -ne 1 -or $allowed[0].IdentityReference.Value -ne $userSid) {
            throw 'The activation pipe grants access outside the current user SID.'
        }
        Write-Output 'PIPE_ACL only current user SID is allowed'

        $invalidRequest = [Text.Encoding]::UTF8.GetBytes("INVALID 1`n")
        $client.Write($invalidRequest)
        $read = $client.ReadAsync([byte[]]::new(1), 0, 1)
        if (!$read.Wait(3000) -or $read.Result -ne 0) {
            throw 'The activation pipe did not reject an invalid request.'
        }
        Write-Output 'INVALID_REQUEST rejected'
    }
    finally {
        $client.Dispose()
    }

    $secondaryPid = Assert-LaunchExitCode 0
    if ($primary.HasExited) {
        throw 'The primary DeskKit process did not remain alive after activation.'
    }
    Write-Output "ACTIVATE primary=$($primary.Id) secondary=$secondaryPid session=$sessionId exit=0"
}
finally {
    if (!$primary.HasExited) {
        $primary.Kill()
        $primary.WaitForExit()
    }
    $primary.Dispose()
}

$restarted = Start-Process -FilePath $executablePath -WindowStyle Hidden -PassThru
try {
    $secondaryPid = Assert-LaunchExitCode 0
    if ($restarted.HasExited) {
        throw 'DeskKit did not reclaim the mutex after the previous primary was killed.'
    }
    Write-Output "RESTART primary=$($restarted.Id) secondary=$secondaryPid session=$sessionId exit=0"
}
finally {
    if (!$restarted.HasExited) {
        $restarted.Kill()
        $restarted.WaitForExit()
    }
    $restarted.Dispose()
}
