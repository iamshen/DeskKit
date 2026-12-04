param([string]$Published = "$PSScriptRoot/../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish")
$ErrorActionPreference = 'Stop'
$hostExe = (Get-Item -LiteralPath (Join-Path $Published 'DeskKit.exe')).FullName
$guardExe = (Get-Item -LiteralPath (Join-Path $Published 'DeskKit.Guard.exe')).FullName
$options = [Threading.NamedWaitHandleOptions]::new()
$options.CurrentUserOnly = $true
$options.CurrentSessionOnly = $true
foreach ($mode in 'release','crash','corrupt','wrong-owner') {
    $root = [IO.Directory]::CreateTempSubdirectory('DeskKit-guard-test-')
    $token = [guid]::NewGuid().ToString('N')
    $ready = [Threading.EventWaitHandle]::new($false,'ManualReset',"DeskKit_IconRecoveryReady_$token",$options)
    $release = [Threading.EventWaitHandle]::new($false,'ManualReset',"DeskKit_IconRecoveryReleased_$token",$options)
    $owner = $null
    $guard = $null
    try {
        $owner = Start-Process $hostExe -ArgumentList @('--preview-fences',('"{0}"' -f $root.FullName)) -PassThru
        $ticks = $owner.StartTime.ToUniversalTime().Ticks
        if ($mode -eq 'wrong-owner') { $ticks++ }
        $guard = Start-Process $guardExe -WindowStyle Hidden -PassThru -ArgumentList @('--watch-icon-recovery',('"{0}"' -f $root.FullName),$token,$owner.Id,$ticks)
        if ($mode -eq 'wrong-owner') {
            if (!$guard.WaitForExit(5000) -or $ready.WaitOne(0)) { throw 'Wrong owner acknowledged.' }
            "mode=wrong-owner acknowledged=False"
            continue
        }
        if (!$ready.WaitOne(5000)) {throw "No handshake in $mode"}
        $snapshot = Join-Path $root.FullName "icon-recovery-$([Security.Principal.WindowsIdentity]::GetCurrent().User.Value).bin"
        if ($mode -eq 'release') {
            [void]$release.Set()
        } else {
            # No valid snapshot exists, so the AOT entry can never change Shell preferences.
            if ($mode -eq 'corrupt') { [IO.File]::WriteAllBytes($snapshot,[byte[]](1,2)) }
            $owner.Kill()
            $owner.WaitForExit()
        }
        $expected = [int]($mode -eq 'corrupt')
        if (!$guard.WaitForExit(8000) -or $guard.ExitCode -ne $expected) {throw "Unexpected guard result in $mode"}
        if ($mode -eq 'corrupt' -and (Get-Item $snapshot).Length -ne 2) {throw 'Recovery modified the invalid snapshot.'}
        "mode=$mode exit=$($guard.ExitCode)"
    } finally {
        [void]$release.Set()
        foreach ($proc in @($guard,$owner)) {
            if ($null -ne $proc) {
                if (!$proc.HasExited) { $proc.Kill(); $proc.WaitForExit() }
                $proc.Dispose()
            }
        }
        $release.Dispose()
        $ready.Dispose()
        if ($root.Parent.FullName -eq [IO.Path]::GetTempPath().TrimEnd('\') -and $root.Name.StartsWith('DeskKit-guard-test-')) { $root.Delete($true) }
    }
}
