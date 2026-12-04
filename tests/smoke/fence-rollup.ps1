param([string]$Exe = "$PSScriptRoot/../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe")

$ErrorActionPreference = 'Stop'
$Exe = (Resolve-Path -LiteralPath $Exe).Path
Add-Type -AssemblyName System.Windows.Forms
if (-not ('FenceRollupSmoke' -as [type])) {
    Add-Type @'
using System;
using System.Runtime.InteropServices;

public static class FenceRollupSmoke
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect
    {
        public int Left, Top, Right, Bottom;
        public int Width { get { return Right - Left; } }
        public int Height { get { return Bottom - Top; } }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [DllImport("user32", CharSet=CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32")] private static extern int GetWindowRgnBox(IntPtr window, out Rect bounds);
    [DllImport("user32")] private static extern bool GetWindowRect(IntPtr window, out Rect bounds);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32")] public static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32")] private static extern bool PostMessage(IntPtr window, uint message, UIntPtr data, IntPtr point);
    [DllImport("user32")] private static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32")] private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32", SetLastError=true)] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32", SetLastError=true)] private static extern bool SetCursorPos(int x, int y);

    public static IntPtr Find(uint pid, string cls)
    {
        IntPtr window = IntPtr.Zero;
        while ((window = FindWindowEx(IntPtr.Zero, window, cls, null)) != IntPtr.Zero)
        {
            uint owner;
            if (GetWindowThreadProcessId(window, out owner) != 0 && owner == pid) return window;
        }
        return IntPtr.Zero;
    }

    public static Rect Bounds(IntPtr window) { Rect r; if (!GetWindowRect(window, out r)) throw new InvalidOperationException(); return r; }
    public static Rect Clip(IntPtr window) { Rect r; return GetWindowRgnBox(window, out r) > 1 ? r : new Rect(); }
    public static void Message(IntPtr window, uint message, uint data, int x, int y)
    {
        var packed = new IntPtr((long)((uint)(ushort)x | ((uint)(ushort)y << 16)));
        if (!PostMessage(window, message, (UIntPtr)data, packed)) throw new InvalidOperationException();
    }
    public static IntPtr NativeHit(IntPtr window, int x, int y)
    {
        if (!SetWindowPos(window, new IntPtr(-1), 0, 0, 0, 0, 0x13)) throw new InvalidOperationException();
        Rect r = Bounds(window);
        return WindowFromPoint(new Point { X = r.Left + x, Y = r.Top + y });
    }
    public static bool EdgeHit(IntPtr window, int x, int y) { return NativeHit(window, x, y) == window; }
    public static int[] Cursor()
    {
        Point p;
        if (!GetCursorPos(out p)) return null;
        return new[] { p.X, p.Y };
    }
    public static void MoveCursor(int x, int y)
    {
        if (!SetCursorPos(x, y)) throw new System.ComponentModel.Win32Exception();
    }
}
'@
}

function Wait-State([string]$label, [scriptblock]$condition) {
    $end = [DateTime]::UtcNow.AddSeconds(6)
    do {
        if (& $condition) { return }
        if ($app.HasExited) { throw "Preview exited $($app.ExitCode): $label" }
        Start-Sleep -Milliseconds 20
    } while ([DateTime]::UtcNow -lt $end)
    throw "Timed out: $label"
}

function Read-Layout { Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json }
function Read-Fence { (Read-Layout).displays[0].fences[0] }
function Find-Window([string]$class) { [FenceRollupSmoke]::Find($app.Id, $class) }
function Command([IntPtr]$window, [uint32]$command) { [FenceRollupSmoke]::Message($window, 0x111, $command, 0, 0) }

function Start-Preview {
    Start-Process -FilePath $Exe -ArgumentList @('--preview-fences', ('"{0}"' -f $profile.FullName)) -PassThru
}

function Stop-Preview {
    Command (Find-Window 'DeskKit.Tray') 2
    if (!$app.WaitForExit(8000) -or $app.ExitCode -ne 0) { throw 'Preview did not exit through its tray.' }
    $app.Dispose()
}

function Wait-Window([IntPtr]$old = [IntPtr]::Zero) {
    Wait-State 'visible rendered fence' {
        $hwnd = Find-Window 'DeskKit.DesktopFence'
        $hwnd -ne 0 -and $hwnd -ne $old -and [FenceRollupSmoke]::IsWindowVisible($hwnd) -and
            [FenceRollupSmoke]::Bounds($hwnd).Height -gt 1
    }
    Find-Window 'DeskKit.DesktopFence'
}

function Enter-Fence([IntPtr]$window, [int]$x, [int]$y) {
    if (![FenceRollupSmoke]::EdgeHit($window, $x, $y)) { throw 'The selected hover point does not hit the preview.' }
    $bounds = [FenceRollupSmoke]::Bounds($window)
    if ($null -ne $oldCursor) { [FenceRollupSmoke]::MoveCursor($bounds.Left + $x, $bounds.Top + $y) }
    [FenceRollupSmoke]::Message($window, 0x0200, 0, $x, $y)
}
function Leave-Fence([IntPtr]$window) {
    $bounds = [FenceRollupSmoke]::Bounds($window)
    $screen = [System.Windows.Forms.Screen]::FromHandle($window).WorkingArea
    $x = if ($bounds.Right + 8 -lt $screen.Right) { $bounds.Right + 8 } else { $bounds.Left - 8 }
    if ($null -ne $oldCursor) { [FenceRollupSmoke]::MoveCursor($x, $bounds.Top + 10) }
    [FenceRollupSmoke]::Message($window, 0x02A3, 0, 0, 0)
}

$temp = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar)
$root = New-Item -ItemType Directory -Path (Join-Path $temp ('deskkit-rollup-' + [Guid]::NewGuid().ToString('N')))
$profile = $root.CreateSubdirectory('layout')
$manifest = Join-Path $profile.FullName 'layout.json'
$oldDpi = [FenceRollupSmoke]::SetThreadDpiAwarenessContext([IntPtr](-4))
$oldCursor = $null
$app = $null
try {
    $oldCursor = [FenceRollupSmoke]::Cursor()
    "input_cursor_available=$($null -ne $oldCursor)"
    $app = Start-Preview
    Wait-State 'tray' { (Find-Window 'DeskKit.Tray') -ne 0 }
    Command (Find-Window 'DeskKit.Tray') 3
    $window = Wait-Window
    $full = [FenceRollupSmoke]::Bounds($window)
    $scale = [FenceRollupSmoke]::GetDpiForWindow($window) / 96.0
    $header = [int][Math]::Round(32 * $scale)
    $strip = [int][Math]::Round(4 * $scale)

    [FenceRollupSmoke]::Message($window, 0x0203, 1, (20 * $scale), (15 * $scale))
    $window = Wait-Window $window
    if ([FenceRollupSmoke]::Bounds($window).Height -ne $header -or !(Read-Fence).is_collapsed) { throw 'Manual rollup did not save.' }
    Stop-Preview
    $app = $null
    $app = Start-Preview
    $window = Wait-Window
    if ([FenceRollupSmoke]::Bounds($window).Height -ne $header) { throw 'Restart did not restore the manual rollup.' }
    Command $window 4
    $window = Wait-Window $window
    if ([FenceRollupSmoke]::Bounds($window).Height -ne $full.Height -or (Read-Fence).is_collapsed) { throw 'Expanding lost the original height.' }
    'manual_title_toggle=True; menu_expanded=True; restart_preserved=True'

    Command $window 5
    $window = Wait-Window $window
    Command $window 7
    $window = Wait-Window $window
    if (!(Read-Fence).auto_collapse -or (Read-Fence).auto_collapse_delay_ms -ne 250) { throw 'Automatic rollup settings were not saved.' }
    Enter-Fence $window (20 * $scale) (20 * $scale)
    Leave-Fence $window
    Wait-State 'automatic rollup to 32 DIP' { [FenceRollupSmoke]::Clip($window).Height -eq $header }
    if ((Read-Fence).is_collapsed -or [FenceRollupSmoke]::Bounds($window).Height -ne $full.Height) { throw 'Transient rollup changed the saved geometry or manual state.' }
    Enter-Fence $window (20 * $scale) (20 * $scale)
    Wait-State 'hover unclips the automatic rollup' { [FenceRollupSmoke]::Clip($window).Height -eq 0 }
    'auto_rollup_32dip=True; pointer_return_restored=True; delay_saved=250'

    Command $window 5
    $window = Wait-Window $window
    Command $window 6
    $window = Wait-Window $window
    if (!(Read-Fence).edge_auto_hide -or (Read-Fence).auto_collapse) { throw 'Edge and auto settings did not remain independent.' }
    $screen = [System.Windows.Forms.Screen]::FromHandle($window)
    $rect = (Read-Fence).rect
    $left = ($screen.WorkingArea.Left - $screen.Bounds.Left) / $scale
    $right = ($screen.WorkingArea.Right - $screen.Bounds.Left) / $scale - $rect.width
    $top = ($screen.WorkingArea.Top - $screen.Bounds.Top) / $scale
    Stop-Preview
    $app = $null

    foreach ($side in 'left','right','top') {
        $saved = Read-Layout
        $fence = $saved.displays[0].fences[0]
        $fence.rect.x = if ($side -eq 'left') { $left } elseif ($side -eq 'right') { $right } else { $left + 80 }
        $fence.rect.y = if ($side -eq 'top') { $top } else { $top + 80 }
        if ($side -eq 'left') {
            $fence.tabs = @($fence.tabs[0], @{ tab_id='test-second'; name='Second'; target_path='desktop://second'; is_mapped_folder=$false })
            $fence | Add-Member -NotePropertyName opacity -NotePropertyValue 0
        } else {
            $fence.opacity = 1
        }
        $saved | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $manifest -Encoding UTF8
        if ($null -ne $oldCursor) {
            [FenceRollupSmoke]::MoveCursor($screen.WorkingArea.Left + $screen.WorkingArea.Width / 2,
                $screen.WorkingArea.Top + $screen.WorkingArea.Height / 2)
        }
        $app = Start-Preview
        $window = Wait-Window
        $bounds = [FenceRollupSmoke]::Bounds($window)
        Wait-State "$side 4 DIP strip" {
            $clip = [FenceRollupSmoke]::Clip($window)
            if ($side -eq 'top') { $clip.Height -eq $strip }
            else { $clip.Width -eq $strip -and $clip.Left -eq $(if ($side -eq 'right') { $bounds.Width - $strip } else { 0 }) }
        }
        $stripPointX = if ($side -eq 'right') { $bounds.Width - 2 } elseif ($side -eq 'left') { 2 } else { $bounds.Width / 2 }
        $stripPointY = if ($side -eq 'top') { 2 } else { $bounds.Height / 2 }
        Wait-State "$side native hit at ($stripPointX,$stripPointY)" {
            [FenceRollupSmoke]::EdgeHit($window, $stripPointX, $stripPointY)
        }
        "edge_${side}_4dip=True; native_hit=True"
        if ($side -ne 'left') {
            $timer = [Diagnostics.Stopwatch]::StartNew()
            Enter-Fence $window $stripPointX $stripPointY
            Start-Sleep -Milliseconds 70
            if ([FenceRollupSmoke]::Clip($window).Width -eq 0) { throw 'Hover revealed the strip before its delay.' }
            Wait-State 'delayed edge reveal' { [FenceRollupSmoke]::Clip($window).Height -eq 0 }
            "edge_${side}_reveal_ms=$($timer.ElapsedMilliseconds)"
            [FenceRollupSmoke]::Message($window, 0x0203, 1, (24 * $scale), (48 * $scale))
            Start-Sleep -Milliseconds 250
            if ((Read-Fence).is_collapsed) { throw 'Double-clicking the tab strip folded the fence.' }
            Leave-Fence $window
            Wait-State 'edge region returns on mouse leave' {
                $clip = [FenceRollupSmoke]::Clip($window)
                if ($side -eq 'top') { $clip.Height -eq $strip } else { $clip.Width -eq $strip }
            }
            'tab_strip_preserved=True; pointer_leave_restored_strip=True'
        }
        Stop-Preview
        $app = $null
    }
    'edge_hit_at_zero_opacity=True; preview_exit=0'
} finally {
    if ($null -ne $app) {
        if (!$app.HasExited) { $app.Kill(); $app.WaitForExit() }
        $app.Dispose()
    }
    if ($null -ne $oldCursor) { [FenceRollupSmoke]::MoveCursor($oldCursor[0], $oldCursor[1]) }
    [void][FenceRollupSmoke]::SetThreadDpiAwarenessContext($oldDpi)
    if ($root.Parent.FullName -eq $temp -and $root.Name -like 'deskkit-rollup-*') { $root.Delete($true) }
}
