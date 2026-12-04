param([Parameter(Mandatory)][string]$Exe)
$ErrorActionPreference = 'Stop'
$folder = [IO.Directory]::CreateTempSubdirectory('DeskKit-memory-pair-')
$state = $folder.CreateSubdirectory('profile')
$files = $folder.CreateSubdirectory('files')
$content = $files.FullName
foreach ($n in 1..12) { [IO.File]::WriteAllText((Join-Path $content "$n.txt"), "fixture") }
$fence = @{id='docs'; title='样本'; rect=@{x=120;y=80;width=320;height=450};tabs=@(@{tab_id='files';target_path=$content;is_mapped_folder=$true})}
@{version=2;displays=@(@{device_id='fixture';resolution=@{width=1920;height=1080};fences=@($fence)})} | ConvertTo-Json -Depth 12 | Set-Content (Join-Path $state.FullName 'layout.json')
$token = [guid]::NewGuid()
$options = [System.Threading.NamedWaitHandleOptions]::new()
$options.CurrentUserOnly = $true
$options.CurrentSessionOnly = $true
$ready = [Threading.EventWaitHandle]::new($false,'ManualReset',"DeskKit_IconRecoveryReady_$($token.ToString('N'))",$options)
$release = [Threading.EventWaitHandle]::new($false,'ManualReset',"DeskKit_IconRecoveryReleased_$($token.ToString('N'))",$options)
$owner = $null
$guard = $null
$snapshot = Join-Path $state.FullName "icon-recovery-$([Security.Principal.WindowsIdentity]::GetCurrent().User.Value).bin"
try {
    $owner = Start-Process $Exe -ArgumentList @('--preview-fences',('"{0}"' -f $state.FullName)) -PassThru
    $ticks = $owner.StartTime.ToUniversalTime().Ticks
    $writer = [IO.BinaryWriter]::new([IO.File]::Create($snapshot))
    try {
        $writer.Write([int]1)
        $writer.Write($token.ToByteArray())
        $writer.Write([int]$owner.Id)
        $writer.Write([long]$ticks)
        $writer.Write($false)
    } finally { $writer.Dispose() }
    $guardExe = Join-Path (Split-Path $Exe) "DeskKit.Guard.exe"
    if (!(Test-Path -LiteralPath $guardExe)) { $guardExe = $Exe }
    $guard = Start-Process $guardExe -ArgumentList @('--watch-icon-recovery',('"{0}"' -f $state.FullName),$token.ToString('N'),$owner.Id,$ticks) -WindowStyle Hidden -PassThru
    if (!$ready.WaitOne(5000)) { throw 'Watchdog handshake timed out.' }
    [IO.File]::Delete($snapshot)
    Start-Sleep -Seconds 5
    $owner.Refresh()
    $guard.Refresh()
    if ($owner.HasExited -or $guard.HasExited) { throw 'A measured process exited.' }
    "hostPreview=$($owner.WorkingSet64) guard=$($guard.WorkingSet64) combined=$($owner.WorkingSet64 + $guard.WorkingSet64)"
} finally {
    [IO.File]::Delete($snapshot)
    [void]$release.Set()
    if ($null -ne $guard) {
        if (!$guard.WaitForExit(5000)) { $guard.Kill(); $guard.WaitForExit() }
        $guard.Dispose()
    }
    if ($null -ne $owner) {
        if (!$owner.HasExited) { $owner.Kill(); $owner.WaitForExit() }
        $owner.Dispose()
    }
    $ready.Dispose()
    $release.Dispose()
    if ($folder.Parent.FullName -eq [IO.Path]::GetTempPath().TrimEnd('\') -and $folder.Name.StartsWith('DeskKit-memory-pair-')) { $folder.Delete($true) }
}
