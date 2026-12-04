param(
    [string]$Executable = (Join-Path $PSScriptRoot '../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe')
)

$ErrorActionPreference = 'Stop'
$published = (Get-Item -LiteralPath $Executable).FullName

if (-not ('DeskKitRecoverySmoke' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class DeskKitRecoverySmoke
{
    private delegate bool EnumCallback(IntPtr window, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumCallback callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr window, EnumCallback callback, IntPtr parameter);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int maxCount);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr window, int command);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport("shell32.dll")] private static extern void SHGetSetSettings(ref ShellState state, uint mask, bool set);

    [StructLayout(LayoutKind.Explicit, Size = 32)]
    private struct ShellState { [FieldOffset(0)] public uint Flags; }

    public static IntPtr IconList()
    {
        uint explorerId;
        if (GetWindowThreadProcessId(GetShellWindow(), out explorerId) == 0)
            return IntPtr.Zero;
        return FindWindow((window, name, pid) => pid == explorerId && name == "SysListView32" && ClassName(GetParent(window)) == "SHELLDLL_DefView");
    }

    public static IntPtr Host(uint ownerId) => FindWindow((window, name, pid) => pid == ownerId && name == "DeskKit.DesktopHost" && (ClassName(GetParent(window)) == "Progman" || ClassName(GetParent(window)) == "WorkerW"));

    public static IntPtr Tray(uint ownerId) => FindWindow((window, name, pid) => pid == ownerId && name == "DeskKit.Tray");

    public static bool CloseHost(IntPtr host) => PostMessage(host, 0x0010, IntPtr.Zero, IntPtr.Zero);

    public static bool RestartFromTray(IntPtr tray) => PostMessage(tray, 0x0111, new IntPtr(1), IntPtr.Zero);

    public static bool IconsHidden()
    {
        var state = new ShellState();
        SHGetSetSettings(ref state, 0x4000, false);
        return (state.Flags & (1u << 12)) != 0;
    }

    public static void SetIconsHidden(bool hidden)
    {
        if (IconsHidden() != hidden)
        {
            var state = new ShellState { Flags = hidden ? 1u << 12 : 0 };
            SHGetSetSettings(ref state, 0x4000, true);
        }
        var list = IconList();
        if (list != IntPtr.Zero && IsWindowVisible(list) == hidden)
            ShowWindowAsync(list, hidden ? 0 : 8);
    }

    private static IntPtr FindWindow(Func<IntPtr, string, uint, bool> match)
    {
        var result = IntPtr.Zero;
        EnumCallback find = (window, ignored) =>
        {
            uint pid;
            GetWindowThreadProcessId(window, out pid);
            if (match(window, ClassName(window), pid))
                result = window;
            return result == IntPtr.Zero;
        };
        EnumWindows((root, ignored) =>
        {
            if (find(root, IntPtr.Zero))
                EnumChildWindows(root, find, IntPtr.Zero);
            return result == IntPtr.Zero;
        }, IntPtr.Zero);
        return result;
    }

    private static string ClassName(IntPtr window)
    {
        var name = new StringBuilder(128);
        return GetClassName(window, name, name.Capacity) > 0 ? name.ToString() : "";
    }
}
'@
}

function Wait-Until([string]$description, [scriptblock]$condition) {
    $deadline = [DateTime]::UtcNow.AddSeconds(8)
    do {
        if (& $condition) { return }
        Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Timed out waiting for $description."
}

function Wait-IconState([bool]$hidden) {
    Wait-Until "Shell preference and actual icon visibility (hidden=$hidden)" {
        $list = [DeskKitRecoverySmoke]::IconList()
        $list -ne 0 -and [DeskKitRecoverySmoke]::IconsHidden() -eq $hidden -and
            [DeskKitRecoverySmoke]::IsWindowVisible($list) -ne $hidden
    }
}

function Start-DeskKit {
    $instance = Start-Process -FilePath $copy -WorkingDirectory $temporary.FullName -PassThru
    $launched.Add($instance)
    Wait-Until "DeskKit window for PID $($instance.Id)" {
        if ($instance.HasExited) { throw "DeskKit exited during startup with code $($instance.ExitCode)." }
        [DeskKitRecoverySmoke]::Host($instance.Id) -ne 0
    }
    return $instance
}

function Close-DeskKit([Diagnostics.Process]$instance) {
    if (![DeskKitRecoverySmoke]::CloseHost([DeskKitRecoverySmoke]::Host($instance.Id)) -or
        !$instance.WaitForExit(8000) -or $instance.ExitCode -ne 0) {
        throw 'DeskKit did not exit normally.'
    }
}

function Get-SnapshotCount {
    @(Get-ChildItem -LiteralPath (Join-Path $temporary.FullName 'cache') -Filter 'icon-recovery-*.bin' -ErrorAction SilentlyContinue).Count
}

function Get-DeskKitWatchdog([Diagnostics.Process]$instance) {
    Get-CimInstance Win32_Process -Filter "ParentProcessId = $($instance.Id)" | Where-Object {
        ($_.ExecutablePath -eq $guardCopy -or $_.ExecutablePath -eq $copy) -and $_.CommandLine -match ' --watch-icon-recovery '
    }
}

$initiallyHidden = [DeskKitRecoverySmoke]::IconsHidden()
Wait-IconState $initiallyHidden
$temporary = [IO.Directory]::CreateTempSubdirectory('deskkit-recovery-smoke-')
$copy = Join-Path $temporary.FullName 'DeskKit.exe'
$guardCopy = Join-Path $temporary.FullName 'DeskKit.Guard.exe'
$launched = [Collections.Generic.List[Diagnostics.Process]]::new()

try {
    Copy-Item -LiteralPath $published -Destination $copy
    Copy-Item -LiteralPath (Join-Path (Split-Path $published) "DeskKit.Guard.exe") -Destination $guardCopy
    New-Item -ItemType File -Path (Join-Path $temporary.FullName 'portable.flag') | Out-Null

    [DeskKitRecoverySmoke]::SetIconsHidden($false)
    Wait-IconState $false
    $instance = Start-DeskKit
    Close-DeskKit $instance
    Wait-IconState $false
    Wait-Until 'early-close snapshot cleanup' { (Get-SnapshotCount) -eq 0 }
    'early_close_exit=0; restored=True'

    $instance = Start-DeskKit
    Wait-IconState $true
    $watcher = Get-DeskKitWatchdog $instance
    if (@($watcher).Count -ne 1) { throw 'DeskKit recovery watchdog missing or ambiguous.' }
    $watcherProcess = Get-Process -Id $watcher.ProcessId
    $instance.Refresh()
    "host_working_set=$($instance.WorkingSet64); host_private_bytes=$($instance.PrivateMemorySize64); watchdog_working_set=$($watcherProcess.WorkingSet64); watchdog_private_bytes=$($watcherProcess.PrivateMemorySize64)"

    for ($restart = 1; $restart -le 2; $restart++) {
        $previousTray = [DeskKitRecoverySmoke]::Tray($instance.Id)
        if ($previousTray -eq 0 -or ![DeskKitRecoverySmoke]::RestartFromTray($previousTray)) {
            throw 'Could not restart DeskKit via its tray command.'
        }
        Wait-Until "watchdog from tray restart $restart to exit" { $watcherProcess.HasExited }
        Wait-Until "new tray window after restart $restart" {
            $tray = [DeskKitRecoverySmoke]::Tray($instance.Id)
            $tray -ne 0 -and $tray -ne $previousTray
        }
        Wait-IconState $true
        $watcher = Get-DeskKitWatchdog $instance
        if (@($watcher).Count -ne 1) { throw "Expected one watchdog after tray restart $restart." }
        $watcherProcess = Get-Process -Id $watcher.ProcessId
        "tray_restart=$restart; active_watchdogs=1; watchdog_pid=$($watcherProcess.Id)"
    }

    Close-DeskKit $instance
    Wait-IconState $false
    Wait-Until 'watchdog and snapshot cleanup' { $watcherProcess.HasExited -and (Get-SnapshotCount) -eq 0 }
    'graceful_exit=0; restored=True'

    $instance = Start-DeskKit
    Wait-IconState $true
    $watcher = Get-DeskKitWatchdog $instance
    if (@($watcher).Count -ne 1) { throw 'DeskKit watchdog missing before forced termination.' }
    $watcherProcess = Get-Process -Id $watcher.ProcessId
    $instance.Kill()
    if (!$instance.WaitForExit(8000)) { throw 'Forced termination of the smoke instance timed out.' }
    Wait-IconState $false
    Wait-Until 'forced-exit watchdog and snapshot cleanup' { $watcherProcess.HasExited -and (Get-SnapshotCount) -eq 0 }
    "forced_exit=$($instance.ExitCode); restored=True"

    $instance = Start-DeskKit
    Wait-IconState $true
    $instance.Kill()
    if (!$instance.WaitForExit(8000)) { throw 'Forced termination before quick restart timed out.' }
    $instance = Start-DeskKit
    Wait-IconState $true
    Close-DeskKit $instance
    Wait-IconState $false
    Wait-Until 'rapid-restart snapshot cleanup' { (Get-SnapshotCount) -eq 0 }
    'rapid_restart_restored=True'

    $instance = Start-DeskKit
    Wait-IconState $true
    $watcher = Get-DeskKitWatchdog $instance
    if (@($watcher).Count -ne 1) { throw 'DeskKit recovery watchdog missing during compensation setup.' }
    $watcherProcess = Get-Process -Id $watcher.ProcessId
    $watcherProcess.Kill()
    if (!$watcherProcess.WaitForExit(8000)) { throw 'Watchdog termination timed out.' }
    $instance.Kill()
    if (!$instance.WaitForExit(8000)) { throw 'Owner termination during compensation setup timed out.' }
    if ((Get-SnapshotCount) -ne 1) { throw 'Expected a pending snapshot after both processes terminated.' }
    $instance = Start-DeskKit
    Wait-IconState $true
    Close-DeskKit $instance
    Wait-IconState $false
    Wait-Until 'startup-compensation snapshot cleanup' { (Get-SnapshotCount) -eq 0 }
    $instance = Start-DeskKit
    Wait-IconState $true
    Close-DeskKit $instance
    Wait-IconState $false
    'startup_compensation_restored=True; repeated_restore=True'

    [DeskKitRecoverySmoke]::SetIconsHidden($true)
    Wait-IconState $true
    $instance = Start-DeskKit
    Close-DeskKit $instance
    Wait-IconState $true
    if ((Get-SnapshotCount) -ne 0) { throw 'An initially hidden desktop left an unexpected snapshot.' }
    'initially_hidden_preserved=True'
} finally {
    foreach ($instance in $launched) {
        if (!$instance.HasExited) {
            $instance.Kill()
            $instance.WaitForExit(8000) | Out-Null
        }
    }
    try {
        Wait-Until 'pending recovery to finish' { (Get-SnapshotCount) -eq 0 }
    } finally {
        [DeskKitRecoverySmoke]::SetIconsHidden($initiallyHidden)
        Wait-IconState $initiallyHidden
        "original_hidden=$initiallyHidden; original_restored=True"
        $tempRoot = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath([IO.Path]::GetTempPath()))
        if ($temporary.Parent.FullName -eq $tempRoot -and $temporary.Name -like 'deskkit-recovery-smoke-*' -and
            (Get-SnapshotCount) -eq 0) {
            $temporary.Delete($true)
        }
    }
}
