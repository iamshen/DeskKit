param([string]$Exe = "$PSScriptRoot/../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe", [switch]$OfflineDisplay, [switch]$CursorFeedback)
$ErrorActionPreference = 'Stop'
if ($CursorFeedback -and $env:USERNAME -ne 'WDAGUtilityAccount') { throw 'Cursor feedback requires Windows Sandbox.' }
$Exe = (Resolve-Path -LiteralPath $Exe).Path
Add-Type -AssemblyName System.Windows.Forms
if (-not ('FenceMoveCheck' -as [type])) {
    Add-Type @"
using System;
using System.Runtime.InteropServices;

public static class FenceMoveCheck {
 [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr prev,string name,string title);
 [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32")] public static extern bool PostMessage(IntPtr h,uint m,UIntPtr w,IntPtr p);
 [DllImport("user32", EntryPoint="SendMessageTimeoutW")] static extern IntPtr SendMessageTimeout(IntPtr h,uint m,UIntPtr w,IntPtr p,uint flags,uint timeout,out UIntPtr result);
 [DllImport("user32")] static extern bool GetWindowRect(IntPtr h,out Rect r);
 [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32")] public static extern uint GetDpiForWindow(IntPtr h);
 [DllImport("user32")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr mode);
 [DllImport("user32")] public static extern bool SetCursorPos(int x, int y);
 [DllImport("user32")] public static extern void mouse_event(uint flags,uint dx,uint dy,uint data,UIntPtr extra);
 [DllImport("user32")] static extern bool GetCursorInfo(ref CursorInfo info);
 [DllImport("user32", ExactSpelling=true)] static extern IntPtr LoadCursorW(IntPtr module, IntPtr cursor);
 [DllImport("user32")] static extern IntPtr WindowFromPoint(Point p);
 [StructLayout(LayoutKind.Sequential)] struct Point { public int X,Y; }
 [StructLayout(LayoutKind.Sequential)] struct CursorInfo { public uint Size,Flags; public IntPtr Cursor; public Point Position; }
 public static bool CursorMatches(int id) {
   var info = new CursorInfo { Size=(uint)Marshal.SizeOf(typeof(CursorInfo)) };
   return GetCursorInfo(ref info) && info.Cursor == LoadCursorW(IntPtr.Zero, new IntPtr(id));
 }
 public static IntPtr HitWindow(int x,int y) { return WindowFromPoint(new Point { X=x, Y=y }); }

 [StructLayout(LayoutKind.Sequential)] public struct Rect {
   public int Left,Top,Right,Bottom;
   public int Width {get{return Right-Left;}}
   public int Height {get{return Bottom-Top;}}
   public override string ToString(){return Left+","+Top+" "+Width+"x"+Height;}
 }

 public static Rect Bounds(IntPtr h){Rect r;if(!GetWindowRect(h,out r))throw new InvalidOperationException("无法读取格子范围");return r;}
 public static bool Ready(IntPtr h){Rect r;return IsWindowVisible(h)&&GetWindowRect(h,out r)&&r.Width>1&&r.Height>1;}
 public static IntPtr Find(uint pid,string cls){
   IntPtr h=IntPtr.Zero;
   while((h=FindWindowEx(IntPtr.Zero,h,cls,null))!=IntPtr.Zero){
     uint owner;if(GetWindowThreadProcessId(h,out owner)!=0 && owner==pid)return h;
   }
   return IntPtr.Zero;
 }

 static void Deliver(IntPtr h,uint msg,UIntPtr w,IntPtr p){
   UIntPtr result;
   if(SendMessageTimeout(h,msg,w,p,2,3000,out result)==IntPtr.Zero)
     throw new InvalidOperationException("向预览发送交互消息超时");
 }

 public static void Mouse(IntPtr h,uint msg,int x,int y){
   var packed=new IntPtr((long)((uint)(ushort)x|((uint)(ushort)y<<16)));
   Deliver(h,msg,new UIntPtr(msg==0x202 ? 0u : 1u),packed);
 }
 public static void Escape(IntPtr h){Deliver(h,0x100,new UIntPtr(27),IntPtr.Zero);}
}
"@
}

function Wait-Hwnd($process, [string]$className, [IntPtr]$previous = [IntPtr]::Zero) {
    $deadline = [DateTime]::UtcNow.AddSeconds(6)
    do {
        $found = [FenceMoveCheck]::Find($process.Id, $className)
        if ($found -ne 0 -and $found -ne $previous -and
            ($className -ne 'DeskKit.DesktopFence' -or [FenceMoveCheck]::Ready($found))) { return $found }
        if ($process.HasExited) { throw "预览提前退出 $($process.ExitCode)" }
        Start-Sleep -Milliseconds 20
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "未找到预览窗口 $className"
}

function Invoke-CommandMessage([IntPtr]$window, [uint32]$command) {
    if (![FenceMoveCheck]::PostMessage($window, 0x111, [UIntPtr]$command, [IntPtr]::Zero)) {
        throw "命令 $command 未送达"
    }
}

function Start-Preview {
    Start-Process -FilePath $Exe -ArgumentList @('--preview-fences', ('"{0}"' -f $profile.FullName)) -PassThru
}

function Stop-Preview($process, [IntPtr]$tray) {
    Invoke-CommandMessage $tray 2
    if (!$process.WaitForExit(8000) -or $process.ExitCode -ne 0) { throw '预览退出失败' }
    $process.Dispose()
}

function Read-FenceLayout {
    $record = Get-Content -LiteralPath $layout -Raw | ConvertFrom-Json
    if ($OfflineDisplay) {
        $history = ConvertTo-Json -InputObject @($record.displays[0], $record.displays[1]) -Depth 9 -Compress
        if ($history -cne $expectedHistory -or $record.displays[2].fences.Count -ne 0) {
            throw 'Move changed the wrong offline snapshot.'
        }
    }
    $display = @($record.displays | Where-Object { @($_.fences).Count -gt 0 -and (!$OfflineDisplay -or $_.device_id -notlike 'fixture-*') })
    if ($display.Count -ne 1 -or @($display[0].fences).Count -ne 1) { throw '预览布局应包含一个格子' }
    $display[0]
}

function Assert-Geometry([IntPtr]$window) {
    $physical = [FenceMoveCheck]::Bounds($window)
    $saved = Read-FenceLayout
    $display = [System.Windows.Forms.Screen]::FromHandle($window)
    if ($saved.device_id -ne $display.DeviceName) { throw '保存的显示器与格子窗口所在屏幕不一致' }
    $scale = [FenceMoveCheck]::GetDpiForWindow($window) / 96.0
    $rect = $saved.fences[0].rect
    if ([Math]::Abs($physical.Left - $display.Bounds.X - $rect.x * $scale) -gt 1 -or
        [Math]::Abs($physical.Top - $display.Bounds.Y - $rect.y * $scale) -gt 1 -or
        [Math]::Abs($physical.Width - $rect.width * $scale) -gt 1 -or
        [Math]::Abs($physical.Height - $rect.height * $scale) -gt 1) {
        throw "持久化范围与格子窗口不一致 $physical"
    }
}

function Assert-Cursor([IntPtr]$window, [int]$x, [int]$y, [int]$id) {
    $r = [FenceMoveCheck]::Bounds($window)
    $sx = $r.Left + $x
    $sy = $r.Top + $y
    if (![FenceMoveCheck]::SetCursorPos($sx, $sy)) { throw 'Cannot move isolated test cursor' }
    $deadline = [DateTime]::UtcNow.AddSeconds(2)
    do {
        Start-Sleep -Milliseconds 30
        if ([FenceMoveCheck]::CursorMatches($id)) { return }
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Wrong cursor at $x,$y, expected $id; window=$window; hit=$([FenceMoveCheck]::HitWindow($sx,$sy))"
}

function Drag-From([IntPtr]$window, [int]$x, [int]$y, [int]$dx, [int]$dy) {
    [FenceMoveCheck]::Mouse($window, 0x201, $x, $y)
    [FenceMoveCheck]::Mouse($window, 0x200, ($x + $dx), ($y + $dy))
    [FenceMoveCheck]::Mouse($window, 0x202, $x, $y)
}

$temporaryPath = Join-Path ([IO.Path]::GetTempPath()) ('DeskKit-Position-' + [Guid]::NewGuid().ToString('N'))
$box = New-Item -Path $temporaryPath -ItemType Directory
$profile = $box.CreateSubdirectory('state')
$layout = Join-Path $profile.FullName 'layout.json'
$previousDpi = [FenceMoveCheck]::SetThreadDpiAwarenessContext([IntPtr](-4))
$proc = $null
try {
    if ($OfflineDisplay) {
        $history = @{id='shared';title='Historical position';rect=@{x=12;y=20;width=210;height=180};tabs=@()}
        $visible = @{id='shared';title='Visible position';rect=@{x=180;y=110;width=310;height=230};tabs=@()}
        @{version=2;displays=@(
            @{device_id='fixture-A';resolution=@{width=640;height=480};fences=@($history)}
            @{device_id='fixture-A';resolution=@{width=1920;height=1080};fences=@()}
            @{device_id='fixture-B';resolution=@{width=1920;height=1080};fences=@($visible)}
        )} | ConvertTo-Json -Depth 9 | Set-Content $layout
        $seed = Get-Content -LiteralPath $layout -Raw | ConvertFrom-Json
        $expectedHistory = ConvertTo-Json -InputObject @($seed.displays[0], $seed.displays[1]) -Depth 9 -Compress
    }
    $proc = Start-Preview
    $tray = Wait-Hwnd $proc 'DeskKit.Tray'
    if (!$OfflineDisplay) { Invoke-CommandMessage $tray 3 }
    $window = Wait-Hwnd $proc 'DeskKit.DesktopFence'
    $before = [FenceMoveCheck]::Bounds($window)
    $scale = [FenceMoveCheck]::GetDpiForWindow($window) / 96.0
    # The default placement touches the right edge. Leave room for three eastward resizes.
    Drag-From $window (32 * $scale) (14 * $scale) (-96 * $scale) (48 * $scale)
    $window = Wait-Hwnd $proc 'DeskKit.DesktopFence' $window
    $after = [FenceMoveCheck]::Bounds($window)
    if ($after.Left -eq $before.Left -or $after.Top -eq $before.Top -or
        $after.Width -ne $before.Width -or $after.Height -ne $before.Height) { throw "拖动失败 $before -> $after" }
    Assert-Geometry $window
    "move_and_saved=$before -> $after"

    if ($OfflineDisplay) {
        if ((Read-FenceLayout).fences[0].title -ne 'Visible position') { throw 'Wrong fence migrated' }
        Stop-Preview $proc $tray
        $proc = Start-Preview
        $tray = Wait-Hwnd $proc 'DeskKit.Tray'
        $window = Wait-Hwnd $proc 'DeskKit.DesktopFence'
        Assert-Geometry $window
        Stop-Preview $proc $tray
        $proc = $null
        'fallback_move_preserved_history_and_restart=True'
        return
    }
    $margin = [int](8 * $scale)
    $inside = [int](6 * $scale)
    $cursorIds = @{ N=32645; NE=32643; E=32644; SE=32642; S=32645; SW=32643; W=32644; NW=32642 }
    if ($CursorFeedback) {
        $r = [FenceMoveCheck]::Bounds($window)
        Assert-Cursor $window ($margin - 1) ($r.Height / 2) 32644
        Assert-Cursor $window $margin ($r.Height / 2) 32512
        Assert-Cursor $window ($r.Width - $margin) ($r.Height / 2) 32644
        Assert-Cursor $window ($r.Width - $margin - 1) ($r.Height / 2) 32512
        Assert-Cursor $window ($r.Width / 2) ($margin - 1) 32645
        Assert-Cursor $window ($r.Width / 2) $margin 32512
        Assert-Cursor $window ($r.Width / 2) ($r.Height - $margin) 32645
        Assert-Cursor $window ($r.Width / 2) ($r.Height - $margin - 1) 32512
    }
    foreach ($dir in 'N','NE','E','SE','S','SW','W','NW') {
        $r = [FenceMoveCheck]::Bounds($window)
        $x = if ($dir.Contains('W')) { $inside } elseif ($dir.Contains('E')) { $r.Width - $inside - 1 } else { $r.Width / 2 }
        $y = if ($dir.Contains('N')) { $inside } elseif ($dir.Contains('S')) { $r.Height - $inside - 1 } else { $r.Height / 2 }
        $dx = if ($dir.Contains('W')) { -16 * $scale } elseif ($dir.Contains('E')) { 16 * $scale } else { 0 }
        $dy = if ($dir.Contains('N')) { -16 * $scale } elseif ($dir.Contains('S')) { 16 * $scale } else { 0 }
        if ($CursorFeedback) {
            Assert-Cursor $window $x $y $cursorIds[$dir]
            # Keep the actual pointer in sync with the captured window as it moves.
            [FenceMoveCheck]::mouse_event(2,0,0,0,[UIntPtr]::Zero)
            try {
                Start-Sleep -Milliseconds 100
                [void][FenceMoveCheck]::SetCursorPos(($r.Left+$x+$dx), ($r.Top+$y+$dy))
                Start-Sleep -Milliseconds 180
                if (![FenceMoveCheck]::CursorMatches($cursorIds[$dir])) { throw "Captured resize cursor changed: $dir" }
            } finally {
                [FenceMoveCheck]::mouse_event(4,0,0,0,[UIntPtr]::Zero)
            }
        } else {
            Drag-From $window $x $y $dx $dy
        }
        $window = Wait-Hwnd $proc 'DeskKit.DesktopFence' $window
        $next = [FenceMoveCheck]::Bounds($window)
        if (($dx -ne 0 -and $r.Width -eq $next.Width) -or ($dy -ne 0 -and $r.Height -eq $next.Height) -or
            ($dx -eq 0 -and $r.Width -ne $next.Width) -or ($dy -eq 0 -and $r.Height -ne $next.Height)) {
            throw "缩放 $dir 失败 $r -> $next"
        }
        Assert-Geometry $window
        "resize_and_saved=$dir $next"
    }

    if ($CursorFeedback) {
        'eight_direction_cursors_and_inner_boundary=True'
        Invoke-CommandMessage $window 4
        $window = Wait-Hwnd $proc 'DeskKit.DesktopFence' $window
        $r = [FenceMoveCheck]::Bounds($window)
        Assert-Cursor $window $inside ($r.Height / 2) 32644
        Assert-Cursor $window ($r.Width / 2) $inside 32512
        Assert-Cursor $window ($r.Width - $inside - 1) ($r.Height - $inside - 1) 32644
        Invoke-CommandMessage $window 4
        $window = Wait-Hwnd $proc 'DeskKit.DesktopFence' $window
        'collapsed_only_horizontal=True'
    }
    $prior = [FenceMoveCheck]::Bounds($window)
    $beforeCancel = Get-Content -LiteralPath $layout -Raw
    [FenceMoveCheck]::Mouse($window,0x201,(30 * $scale),(15 * $scale))
    [FenceMoveCheck]::Mouse($window,0x200,(62 * $scale),(47 * $scale))
    [FenceMoveCheck]::Escape($window)
    if ([FenceMoveCheck]::Bounds($window).ToString() -ne $prior.ToString() -or (Get-Content -LiteralPath $layout -Raw) -cne $beforeCancel) {
        throw '取消手势没有恢复窗口或保持布局'
    }
    'cancel_restored=True; layout_unchanged=True'

    $currentDisplay = [System.Windows.Forms.Screen]::FromHandle($window)
    $secondary = [System.Windows.Forms.Screen]::AllScreens | Where-Object { $_.DeviceName -ne $currentDisplay.DeviceName } | Select-Object -First 1
    if ($null -ne $secondary) {
        $x = [int](32 * $scale)
        $y = [int](14 * $scale)
        $dx = $secondary.WorkingArea.Left + $secondary.WorkingArea.Width / 2 - $prior.Left - $x
        $dy = $secondary.WorkingArea.Top + $secondary.WorkingArea.Height / 2 - $prior.Top - $y
        Drag-From $window $x $y $dx $dy
        $window = Wait-Hwnd $proc 'DeskKit.DesktopFence' $window
        Assert-Geometry $window
        if ((Read-FenceLayout).device_id -ne $secondary.DeviceName) { throw '跨屏拖动没有保存目标屏幕' }
        "cross_monitor_saved=$($secondary.DeviceName)"
    } else {
        'cross_monitor_hardware=not_available'
    }

    Invoke-CommandMessage $window 3
    $window = Wait-Hwnd $proc 'DeskKit.DesktopFence' $window
    if (!(Read-FenceLayout).fences[0].is_locked) { throw '锁定状态未保存' }
    $locked = [FenceMoveCheck]::Bounds($window)
    $scale = [FenceMoveCheck]::GetDpiForWindow($window) / 96.0
    if ($CursorFeedback) {
        Assert-Cursor $window ($locked.Width - $inside - 1) ($locked.Height - $inside - 1) 32512
        'locked_cursor_arrow=True'
    }
    $beforeLockedDrag = Get-Content -LiteralPath $layout -Raw
    Drag-From $window (32 * $scale) (14 * $scale) (32 * $scale) (32 * $scale)
    Drag-From $window ($locked.Width - 2) ($locked.Height - 2) (16 * $scale) (16 * $scale)
    if ([FenceMoveCheck]::Bounds($window).ToString() -ne $locked.ToString() -or (Get-Content -LiteralPath $layout -Raw) -cne $beforeLockedDrag) {
        throw '已锁定格子仍可移动或缩放'
    }

    Invoke-CommandMessage $window 101
    $window = Wait-Hwnd $proc 'DeskKit.DesktopFence' $window
    $listFence = (Read-FenceLayout).fences[0]
    if ($listFence.view_mode -ne 'list' -or !$listFence.is_locked -or [FenceMoveCheck]::Bounds($window).ToString() -ne $locked.ToString()) {
        throw '列表视图命令与位置锁定不能同时工作'
    }
    Invoke-CommandMessage $window 100
    $window = Wait-Hwnd $proc 'DeskKit.DesktopFence' $window
    $gridFence = (Read-FenceLayout).fences[0]
    if ($gridFence.view_mode -ne 'icon_grid' -or !$gridFence.is_locked) { throw '网格视图命令或锁定状态回归' }
    'grid_list_commands_preserve_lock=True'

    Stop-Preview $proc $tray
    $proc = $null
    $proc = Start-Preview
    $tray = Wait-Hwnd $proc 'DeskKit.Tray'
    $window = Wait-Hwnd $proc 'DeskKit.DesktopFence'
    Assert-Geometry $window
    if (!(Read-FenceLayout).fences[0].is_locked -or [FenceMoveCheck]::Bounds($window).ToString() -ne $locked.ToString()) {
        throw '重启未恢复锁定状态与位置'
    }
    'locked_move_and_resize_blocked=True; restart_preserved_geometry_and_lock=True'

    Invoke-CommandMessage $window 3
    $window = Wait-Hwnd $proc 'DeskKit.DesktopFence' $window
    if ((Read-FenceLayout).fences[0].is_locked) { throw '解除锁定未保存' }
    Drag-From $window (32 * $scale) (14 * $scale) (-24 * $scale) (-24 * $scale)
    $window = Wait-Hwnd $proc 'DeskKit.DesktopFence' $window
    Assert-Geometry $window
    'unlocked_move_saved=True'
    Stop-Preview $proc $tray
    $proc = $null
    'preview_exit=0'
} finally {
    if ($null -ne $proc) {
        if (!$proc.HasExited) { $proc.Kill(); $proc.WaitForExit() }
        $proc.Dispose()
    }
    [void][FenceMoveCheck]::SetThreadDpiAwarenessContext($previousDpi)
    $temp = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar)
    if ($box.Parent.FullName -eq $temp -and $box.Name -like 'DeskKit-Position-*') { $box.Delete($true) }
}
