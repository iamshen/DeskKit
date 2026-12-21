# Map run.ps1 and product.zip read-only at C:\fixture, and empty C:\results.
# Run in Windows Sandbox with networking and clipboard redirection disabled.
$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path 'C:\fixture\product.zip' -PathType Leaf) -or
    !(Test-Path 'C:\results' -PathType Container)) { throw 'Windows Sandbox guest required.' }
$report = 'C:\results\result.txt'
function Record([string]$line) { Add-Content -LiteralPath $report -Value $line -Encoding UTF8 }
function Wait-For([scriptblock]$probe, [string]$failure) {
    $end = (Get-Date).AddSeconds(12)
    while ((Get-Date) -lt $end) {
        $value = & $probe
        if ($value) { return $value }
        Start-Sleep -Milliseconds 125
    }
    throw $failure
}
function Hash([string]$path) { (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash }

try {
    Add-Type -AssemblyName System.Windows.Forms,System.IO.Compression.FileSystem,UIAutomationClient,UIAutomationTypes
    Add-Type @"
using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
public static class ExplorerDrop {
    public delegate bool Visit(IntPtr hwnd, IntPtr arg);
    [DllImport("user32")] private static extern bool EnumWindows(Visit callback, IntPtr arg);
    [DllImport("user32")] private static extern bool EnumChildWindows(IntPtr parent, Visit callback, IntPtr arg);
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32", CharSet=CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int count);
    [DllImport("user32", CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder name, int count);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32")] public static extern IntPtr GetAncestor(IntPtr hwnd, uint flag);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32")] public static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32")] public static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32")] public static extern bool ShowWindow(IntPtr hwnd, int command);
    [DllImport("user32")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32")] private static extern void mouse_event(uint flags, uint x, uint y, uint data, UIntPtr extra);
    [DllImport("user32")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32")] public static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr key, IntPtr parameter);
    [DllImport("user32", CharSet=CharSet.Unicode)] public static extern IntPtr GetProp(IntPtr hwnd, string name);
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct Point {
        public int X, Y;
        public Point(int x, int y) { X = x; Y = y; }
    }
    public static string Caption(IntPtr hwnd) {
        var text = new StringBuilder(256);
        GetWindowText(hwnd, text, text.Capacity);
        return text.ToString();
    }
    public static string ClassName(IntPtr hwnd) {
        var text = new StringBuilder(80);
        GetClassName(hwnd, text, text.Capacity);
        return text.ToString();
    }
    public static uint Owner(IntPtr hwnd) {
        uint pid;
        GetWindowThreadProcessId(hwnd, out pid);
        return pid;
    }
    public static IntPtr Find(string cls, uint pid, bool children) {
        IntPtr result = IntPtr.Zero;
        Visit scan = delegate(IntPtr hwnd, IntPtr unused) {
            if (ClassName(hwnd) != cls || (pid != 0 && Owner(hwnd) != pid)) return true;
            result = hwnd;
            return false;
        };
        EnumWindows(delegate(IntPtr hwnd, IntPtr arg) {
            if (!scan(hwnd, arg)) return false;
            if (children) EnumChildWindows(hwnd, scan, arg);
            return result == IntPtr.Zero;
        }, IntPtr.Zero);
        return result;
    }
    public static IntPtr FindConflict(string localizedTitle) {
        IntPtr result = IntPtr.Zero;
        EnumWindows(delegate(IntPtr hwnd, IntPtr arg) {
            if (!IsWindowVisible(hwnd)) return true;
            string title = Caption(hwnd);
            if (title != localizedTitle && !title.Equals("Replace or Skip Files", StringComparison.OrdinalIgnoreCase))
                return true;
            result = hwnd;
            return false;
        }, IntPtr.Zero);
        return result;
    }
    public static void Key(byte key) {
        keybd_event(key, 0, 0, UIntPtr.Zero);
        keybd_event(key, 0, 2, UIntPtr.Zero);
    }
    public static void DoubleClick(Point point) {
        if (!SetCursorPos(point.X, point.Y)) throw new InvalidOperationException("Could not move the guest pointer");
        for (int i = 0; i < 2; i++) {
            Thread.Sleep(80);
            mouse_event(2, 0, 0, 0, UIntPtr.Zero);
            mouse_event(4, 0, 0, 0, UIntPtr.Zero);
        }
    }
    public static void Drag(Point start, Point end, byte modifier, bool cancel) {
        if (!SetCursorPos(start.X, start.Y)) throw new InvalidOperationException("Could not move the guest pointer");
        Thread.Sleep(100);
        mouse_event(2, 0, 0, 0, UIntPtr.Zero);
        try {
            Thread.Sleep(100);
            keybd_event(modifier, 0, 0, UIntPtr.Zero);
            for (int i = 1; i <= 25; i++) {
                Thread.Sleep(40);
                SetCursorPos(start.X + (end.X - start.X) * i / 25, start.Y + (end.Y - start.Y) * i / 25);
            }
            Thread.Sleep(500);
            if (cancel) {
                keybd_event(modifier, 0, 2, UIntPtr.Zero);
                Key(0x1B);
                Thread.Sleep(400);
            }
        }
        finally {
            mouse_event(4, 0, 0, 0, UIntPtr.Zero); Thread.Sleep(350); keybd_event(modifier, 0, 2, UIntPtr.Zero);
        }
    }
}
"@

    function File-Point([string]$name) {
        $root = [Windows.Automation.AutomationElement]::FromHandle($explorer)
        $isItem = [Windows.Automation.PropertyCondition]::new(
            [Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::ListItem)
        $point = Wait-For {
            $items = $root.FindAll([Windows.Automation.TreeScope]::Descendants, $isItem)
            foreach ($item in $items) {
                $state = $item.Current
                if ($state.Name -notin @($name, [IO.Path]::GetFileNameWithoutExtension($name)) -or $state.IsOffscreen) { continue }
                $box = $state.BoundingRectangle
                if ($box.Width -gt 0 -and $box.Height -gt 0) {
                    New-Object ExplorerDrop+Point ([int]($box.Left + $box.Width / 2)), ([int]($box.Top + $box.Height / 2))
                    break
                }
            }
        } "Explorer UI Automation could not find $name"
        if ([ExplorerDrop]::GetAncestor([ExplorerDrop]::WindowFromPoint($point), 2) -ne $explorer) {
            throw "Another window covers Explorer file $name"
        }
        return $point
    }

    [ExplorerDrop]::SetThreadDpiAwarenessContext([IntPtr](-4)) | Out-Null
    $build = Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
    Record ('guest Windows {0} {1}.{2}' -f $build.DisplayVersion, $build.CurrentBuildNumber, $build.UBR)
    [IO.Compression.ZipFile]::ExtractToDirectory('C:\fixture\product.zip', 'C:\DeskKit')
    $exe = 'C:\DeskKit\DeskKit.exe'
    Record "DeskKit.exe SHA256 $(Hash $exe)"
    $data = 'C:\DeskKit\data'
    $source = 'C:\DropSource'
    $target = 'C:\DropTarget'
    $childDir = Join-Path $target 'Current'
    New-Item -ItemType Directory -Path $data,$source,$childDir | Out-Null
    $copy = 'copy-' + [char]0x6D4B + [char]0x8BD5 + '.txt'
    $move = 'move-shift.txt'
    $conflict = 'same-name.txt'
    $cancel = 'cancel-drag.txt'
    $hashes = @{}
    foreach ($name in @($copy,$move,$conflict,$cancel)) {
        $path = Join-Path $source $name
        [IO.File]::WriteAllText($path, "Source payload: $name")
        $hashes[$name] = Hash $path
    }
    $existing = Join-Path $childDir $conflict
    [IO.File]::WriteAllText($existing, 'Original destination payload')
    $existingHash = Hash $existing
    $display = [Windows.Forms.Screen]::PrimaryScreen
    $area = $display.WorkingArea
    $fence = @{id='inbound'; title='Inbound OLE probe'; view_mode='list'; rect=@{x=36; y=104; width=254; height=220};
        tabs=@(@{tab_id='root'; target_path=$target; is_mapped_folder=$true})}
    $layout = Join-Path $data 'layout.json'
    @{version=2; theme=@{mode='light'; global_opacity=1}; displays=@(@{device_id=$display.DeviceName;
        resolution=@{width=$display.Bounds.Width; height=$display.Bounds.Height}; fences=@($fence)})} |
        ConvertTo-Json -Depth 8 -Compress | Set-Content -LiteralPath $layout -Encoding ASCII

    $hostProcess = Start-Process -FilePath $exe -PassThru
    $window = Wait-For {
        $handle = [ExplorerDrop]::Find('DeskKit.DesktopFence',$hostProcess.Id,$true)
        if ($handle -ne [IntPtr]::Zero -and [ExplorerDrop]::IsWindowVisible($handle) -and
            [ExplorerDrop]::GetProp($handle,'OleDropTargetInterface') -ne [IntPtr]::Zero) { $handle }
    } 'Mapped Explorer desktop fence did not register a native drop target'
    $rootWindow = [ExplorerDrop]::GetAncestor($window,2)
    if ((Get-Process -Id ([ExplorerDrop]::Owner($rootWindow))).ProcessName -ne 'explorer') {
        throw 'Mapped fence was not attached to the actual Explorer desktop'
    }
    $box = New-Object ExplorerDrop+Rect
    if (![ExplorerDrop]::GetWindowRect($window,[ref]$box)) { throw 'Cannot read the mounted fence bounds' }
    $dpi = [ExplorerDrop]::GetDpiForWindow($window) / 96
    $folderPoint = New-Object ExplorerDrop+Point ($box.Left + 54 * $dpi), ($box.Top + 54 * $dpi)
    $dropPoint = New-Object ExplorerDrop+Point ($box.Left + 78 * $dpi), ($box.Top + 147 * $dpi)
    Wait-For { [ExplorerDrop]::WindowFromPoint($folderPoint) -eq $window } 'Mapped subdirectory row is not natively hit-testable' | Out-Null
    [ExplorerDrop]::DoubleClick($folderPoint)
    Start-Sleep -Milliseconds 350

    Start-Process -FilePath (Join-Path $env:WINDIR 'explorer.exe') -ArgumentList $source
    $shell = New-Object -ComObject Shell.Application
    $explorer = Wait-For {
        foreach ($instance in @($shell.Windows())) {
            try {
                if ($instance.LocationURL -and ([uri]$instance.LocationURL).LocalPath -eq $source) {
                    [IntPtr]([long]$instance.HWND)
                    break
                }
            } catch [Runtime.InteropServices.COMException] { }
        }
    } 'Explorer did not open the isolated source directory'
    [ExplorerDrop]::ShowWindow($explorer,9) | Out-Null
    $width = [Math]::Max(530,[int]($area.Width * .54))
    if (![ExplorerDrop]::SetWindowPos($explorer,[IntPtr]::Zero,($area.Right - $width),($area.Top + 35),$width,
            ($area.Height - 100),0x40)) { throw 'Could not position Explorer in the guest' }
    if ([ExplorerDrop]::WindowFromPoint($dropPoint) -ne $window) { throw 'Explorer covers the mapped drop target' }
    Record "source=$([ExplorerDrop]::ClassName($explorer)) target=$([ExplorerDrop]::ClassName($window)) root=$([ExplorerDrop]::ClassName($rootWindow))"
    $layoutHash = Hash $layout

    [ExplorerDrop]::Drag((File-Point $copy),$dropPoint,0x11,$false)
    $copied = Join-Path $childDir $copy
    Wait-For { Test-Path -LiteralPath $copied -PathType Leaf } 'Ctrl drop did not copy into the current mapped subdirectory' | Out-Null
    if ((Hash $copied) -ne $hashes[$copy] -or (Hash (Join-Path $source $copy)) -ne $hashes[$copy]) { throw 'Copy bytes changed' }
    Record "copy: both endpoints retain SHA-256 $($hashes[$copy])"

    [ExplorerDrop]::Drag((File-Point $move),$dropPoint,0x10,$false)
    $moved = Join-Path $childDir $move
    Wait-For {
        (Test-Path -LiteralPath $moved -PathType Leaf) -and !(Test-Path -LiteralPath (Join-Path $source $move))
    } 'Shift drop did not move into the current mapped subdirectory' | Out-Null
    if ((Hash $moved) -ne $hashes[$move]) { throw 'Move bytes changed' }
    Record "move: source removed, target SHA-256 $($hashes[$move])"

    [ExplorerDrop]::Drag((File-Point $conflict),$dropPoint,0x11,$false)
    $localizedTitle = -join (0x66FF,0x6362,0x6216,0x8DF3,0x8FC7,0x6587,0x4EF6 | ForEach-Object { [char]$_ })
    $dialog = Wait-For {
        $handle = [ExplorerDrop]::FindConflict($localizedTitle)
        if ($handle -ne [IntPtr]::Zero) { $handle }
    } 'Same-name copy did not display the native conflict dialog'
    Record "conflict dialog=$([ExplorerDrop]::Caption($dialog)) class=$([ExplorerDrop]::ClassName($dialog))"
    [ExplorerDrop]::SetForegroundWindow($dialog) | Out-Null
    Wait-For { [ExplorerDrop]::GetForegroundWindow() -eq $dialog } 'Native conflict dialog did not take keyboard focus' | Out-Null
    [ExplorerDrop]::Key(0x1B)
    Wait-For { ![ExplorerDrop]::IsWindowVisible($dialog) } 'Escape did not close the conflict dialog' | Out-Null
    if ((Hash (Join-Path $source $conflict)) -ne $hashes[$conflict] -or (Hash $existing) -ne $existingHash) {
        throw 'Canceling the conflict changed an endpoint'
    }
    Record "conflict Escape: source $($hashes[$conflict]), target $existingHash"

    [ExplorerDrop]::Drag((File-Point $cancel),$dropPoint,0x11,$true)
    Start-Sleep -Milliseconds 700
    if ((Hash (Join-Path $source $cancel)) -ne $hashes[$cancel] -or
        (Test-Path -LiteralPath (Join-Path $childDir $cancel))) { throw 'Canceling the drag changed an endpoint' }
    if ((Hash $layout) -ne $layoutHash -or @(Get-ChildItem -LiteralPath $target -File).Count -ne 0 -or
        @(Get-ChildItem -LiteralPath $childDir -File).Count -ne 3) { throw 'Unexpected file or layout mutation after drops' }
    Record "drag Escape before release: unchanged source SHA-256 $($hashes[$cancel]); no new target"
    $outbound = Join-Path $source 'Outbound'
    New-Item -ItemType Directory -Path $outbound | Out-Null
    $destination = File-Point 'Outbound'
    [ExplorerDrop]::Drag($folderPoint,$destination,0x11,$false)
    $sent = Wait-For { Get-ChildItem -LiteralPath $outbound -File | Select-Object -First 1 } 'No file copied from mapped fence to Explorer'
    $origin = Join-Path $childDir $sent.Name
    if ((Hash $origin) -ne (Hash $sent.FullName)) { throw 'Outbound copy content mismatch' }
    Record "PASS mapped subdirectory to Explorer: $($sent.Name) SHA-256 $(Hash $origin)"
    $tray = [ExplorerDrop]::Find('DeskKit.Tray',$hostProcess.Id,$false)
    if ($tray -eq [IntPtr]::Zero -or ![ExplorerDrop]::PostMessage($tray,0x111,[IntPtr]2,[IntPtr]::Zero)) {
        throw 'Could not request exit on the hidden native tray window'
    }
    if (!$hostProcess.WaitForExit(6000) -or $hostProcess.ExitCode -ne 0) { throw 'Normal host exit failed' }
    Record 'PASS guest Explorer pointer drops into current mapped subdirectory; copy, move, conflict and cancel; exit=0'
}
catch { Record "FAIL $($_ | Out-String)" }
finally { shutdown.exe /s /t 0 }
