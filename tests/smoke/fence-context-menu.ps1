param(
    [string]$Exe = "$PSScriptRoot/../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe",
    [string]$RequireExtensionLike,
    [switch]$InspectOnly
)

$ErrorActionPreference = 'Stop'
$app = (Resolve-Path -LiteralPath $Exe).Path
Add-Type @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class FenceContextSmoke {
    public struct Rect { public int Left, Top, Right, Bottom; }
    public struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct Monitor {
        public int Size; public Rect Screen, Work; public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct MenuBar {
        public int Size; public Rect Bounds; public IntPtr Menu, FocusWindow; public uint Flags;
    }
    delegate bool Visitor(IntPtr window, IntPtr argument);
    [DllImport("user32")] static extern bool EnumWindows(Visitor visit, IntPtr argument);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder value, int max);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr window, StringBuilder value, int max);
    [DllImport("user32")] static extern IntPtr MonitorFromPoint(Point point, uint flags);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor, ref Monitor info);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32")] public static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr window, out Rect bounds);
    [DllImport("user32")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32")] public static extern bool PostMessageW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32")] static extern IntPtr SendMessageTimeoutW(IntPtr window, uint message, UIntPtr wParam,
        IntPtr lParam, uint flags, uint milliseconds, out UIntPtr result);
    [DllImport("user32")] static extern bool GetMenuBarInfo(IntPtr window, int id, int item, ref MenuBar info);
    [DllImport("user32")] public static extern int GetMenuItemCount(IntPtr menu);
    [DllImport("user32")] public static extern IntPtr GetSubMenu(IntPtr menu, int item);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetMenuString(IntPtr menu, int item, StringBuilder text, int max, uint flags);
    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr window, uint id, ref Guid contract, out AccessibleMenu menu);

    [ComImport, Guid("618736E0-3C3D-11CF-810C-00AA00389B71"), InterfaceType(ComInterfaceType.InterfaceIsIDispatch)]
    interface AccessibleMenu {
        [DispId(-5001)] int ChildCount { get; }
        [DispId(-5003)] string this[[MarshalAs(UnmanagedType.Struct)] object child] { get; }
        [DispId(-5018)] void accDoDefaultAction([MarshalAs(UnmanagedType.Struct)] object child);
    }

    public static Monitor Primary() {
        var info = new Monitor { Size = Marshal.SizeOf(typeof(Monitor)) };
        if (!GetMonitorInfo(MonitorFromPoint(default(Point), 1), ref info)) throw new InvalidOperationException("No primary monitor.");
        return info;
    }

    public static IntPtr Find(uint pid, string cls, string title) {
        IntPtr found = IntPtr.Zero;
        EnumWindows((window, _) => {
            uint owner; GetWindowThreadProcessId(window, out owner);
            if ((pid != 0 && owner != pid) || !IsWindowVisible(window)) return true;
            var value = new StringBuilder(512);
            GetClassName(window, value, value.Capacity);
            if (value.ToString() != cls) return true;
            GetWindowText(window, value, value.Capacity);
            if (value.ToString().IndexOf(title, StringComparison.Ordinal) < 0) return true;
            if (cls == "DeskKit.DesktopFence") {
                Rect bounds;
                if (!GetWindowRect(window, out bounds) || bounds.Right - bounds.Left <= 1) return true;
            }
            found = window;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    public static IntPtr Menu(IntPtr window) {
        var info = new MenuBar { Size = Marshal.SizeOf(typeof(MenuBar)) };
        return GetMenuBarInfo(window, -4, 0, ref info) ? info.Menu : IntPtr.Zero;
    }

    public static string[] Labels(IntPtr menu) {
        var labels = new string[Math.Max(0, GetMenuItemCount(menu))];
        for (int i = 0; i < labels.Length; i++) {
            var value = new StringBuilder(512);
            GetMenuString(menu, i, value, value.Capacity, 0x0400);
            labels[i] = value.ToString().Replace("&", "");
        }
        return labels;
    }

    public static bool InitSubmenu(IntPtr owner, IntPtr child, int position) {
        UIntPtr result;
        return SendMessageTimeoutW(owner, 0x0117, (UIntPtr)(ulong)child.ToInt64(),
            new IntPtr(position), 2, 3000, out result) != IntPtr.Zero;
    }

    public static bool Choose(IntPtr popup, string expected) {
        var contract = typeof(AccessibleMenu).GUID;
        AccessibleMenu menu;
        Marshal.ThrowExceptionForHR(AccessibleObjectFromWindow(popup, unchecked((uint)-4), ref contract, out menu));
        try {
            string prefix = expected.Split('(')[0].Trim();
            for (int child = 1; child <= menu.ChildCount; child++) {
                string label;
                try { label = menu[child]; }
                catch (COMException error) when (error.HResult == unchecked((int)0x80020003)) { continue; }
                if (label != null && label.Replace("&", "").StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) {
                    menu.accDoDefaultAction(child);
                    return true;
                }
            }
            return false;
        } finally { Marshal.ReleaseComObject(menu); }
    }

    public static IntPtr Packed(int x, int y) { return new IntPtr((long)((uint)(ushort)x | ((uint)(ushort)y << 16))); }
}
'@

function Wait-Handle([scriptblock]$Probe, [string]$Description) {
    $deadline = [DateTime]::UtcNow.AddSeconds(7)
    do {
        $handle = & $Probe
        if ($handle -ne [IntPtr]::Zero) { return $handle }
        Start-Sleep -Milliseconds 40
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Timeout waiting for $Description."
}

function Find-Position($Labels, [string]$Pattern) {
    for ($index = 0; $index -lt $Labels.Length; $index++) {
        if ($Labels[$index] -match $Pattern) { return $index }
    }
    throw "Missing menu item display pattern '$Pattern' in $($Labels -join ' | ')."
}

function Wait-WindowClosed([uint32]$OwnerPid, [string]$ClassName, [string]$Title = '') {
    $deadline = [DateTime]::UtcNow.AddSeconds(5)
    do {
        if ([FenceContextSmoke]::Find($OwnerPid, $ClassName, $Title) -eq [IntPtr]::Zero) { return }
        Start-Sleep -Milliseconds 40
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "The $ClassName window did not close."
}

$sandbox = [IO.Directory]::CreateTempSubdirectory('deskkit-context-menu-')
$tmp = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath([IO.Path]::GetTempPath()))
if ($sandbox.Parent.FullName -ne $tmp -or !$sandbox.Name.StartsWith('deskkit-context-menu-')) {
    throw "Unexpected smoke directory $($sandbox.FullName)."
}
$previousDpi = [FenceContextSmoke]::SetThreadDpiAwarenessContext([IntPtr](-4))
$preview = $null
$fence = [IntPtr]::Zero
$properties = [IntPtr]::Zero
try {
    $folder = $sandbox.CreateSubdirectory('files').FullName
    $file = 'DeskKitContextSmoke-' + [Guid]::NewGuid().ToString('N').Substring(0, 10)
    $filePath = Join-Path $folder "$file.txt"
    Set-Content -LiteralPath $filePath -Value 'shell properties fixture' -Encoding utf8NoBOM
    $initialHash = (Get-FileHash -LiteralPath $filePath).Hash
    $monitor = [FenceContextSmoke]::Primary()
    $layoutPath = Join-Path $sandbox.FullName 'layout.json'
    @{
        version = 2
        displays = @(@{
            device_id = $monitor.Device
            resolution = @{ width = $monitor.Screen.Right - $monitor.Screen.Left; height = $monitor.Screen.Bottom - $monitor.Screen.Top }
            fences = @(@{
                id = 'menu-fence'; title = 'Native menu smoke'; rect = @{ x = 100; y = 100; width = 320; height = 260 }
                tabs = @(@{ tab_id = 'folder'; name = 'Temporary files'; target_path = $folder; is_mapped_folder = $true })
            })
        })
    } | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $layoutPath -Encoding utf8NoBOM
    $initialLayout = (Get-FileHash -LiteralPath $layoutPath).Hash

    $launch = [Diagnostics.ProcessStartInfo]::new($app)
    $launch.UseShellExecute = $false
    $launch.CreateNoWindow = $true
    $launch.ArgumentList.Add('--preview-fences')
    $launch.ArgumentList.Add($sandbox.FullName)
    $preview = [Diagnostics.Process]::Start($launch)
    $fence = Wait-Handle { [FenceContextSmoke]::Find($preview.Id, 'DeskKit.DesktopFence', 'Native menu smoke') } 'native fence'
    $bounds = [FenceContextSmoke+Rect]::new()
    if (![FenceContextSmoke]::GetWindowRect($fence, [ref]$bounds)) { throw 'No visible fence bounds.' }
    $scale = [FenceContextSmoke]::GetDpiForWindow($fence) / 96.0
    $filePoint = [FenceContextSmoke]::Packed($bounds.Left + [int](28 * $scale), $bounds.Top + [int](54 * $scale))
    if (![FenceContextSmoke]::PostMessageW($fence, 0x007B, $fence, $filePoint)) { throw 'Cannot request the file menu.' }
    $popup = Wait-Handle { [FenceContextSmoke]::Find($preview.Id, '#32768', '') } 'file popup HWND'
    $menu = Wait-Handle { [FenceContextSmoke]::Menu($popup) } 'native popup HMENU'
    $labels = [FenceContextSmoke]::Labels($menu)
    $propertyPosition = Find-Position $labels '^(Properties|属性|內容)([(]|$)'
    $sendPosition = Find-Position $labels '^(Send to|发送到|傳送到)([(]|$)'
    Write-Output "NATIVE_MENU rows=$($labels.Length) properties=$($labels[$propertyPosition])"
    if ($RequireExtensionLike) {
        $extension = @($labels | Where-Object { $_ -like $RequireExtensionLike })
        if (!$extension) { throw "Expected Shell extension item was absent. $($labels -join ' | ')" }
        Write-Output "EXTENSION $($extension -join ' | ')"
    }

    $sendMenu = [FenceContextSmoke]::GetSubMenu($menu, $sendPosition)
    $before = @([FenceContextSmoke]::Labels($sendMenu) | Where-Object { $_ })
    if ($sendMenu -eq [IntPtr]::Zero -or ![FenceContextSmoke]::InitSubmenu($fence, $sendMenu, $sendPosition)) {
        throw 'Cannot initialize the native Send to submenu.'
    }
    $sendLabels = @([FenceContextSmoke]::Labels($sendMenu) | Where-Object { $_ })
    if (!$sendLabels -or ($sendLabels.Count -eq 1 -and $sendLabels[0] -match '^(Empty|空|无)')) {
        throw 'The dynamic submenu contains no destinations.'
    }
    Write-Output "DYNAMIC_SUBMENU before=$($before.Count) destinations=$($sendLabels.Count)"

    $null = [FenceContextSmoke]::PostMessageW($fence, 0x001F, 0, 0)
    Wait-WindowClosed $preview.Id '#32768'
    if (!$InspectOnly) {
        $null = [FenceContextSmoke]::PostMessageW($fence, 0x007B, $fence, $filePoint)
        $popup = Wait-Handle { [FenceContextSmoke]::Find($preview.Id, '#32768', '') } 'file popup for Properties'
        if (![FenceContextSmoke]::Choose($popup, $labels[$propertyPosition])) { throw 'Cannot select native Properties.' }
        $properties = Wait-Handle { [FenceContextSmoke]::Find(0, '#32770', $file) } 'properties for the temporary file'
        $null = [FenceContextSmoke]::PostMessageW($properties, 0x0010, 0, 0)
        Wait-WindowClosed 0 '#32770' $file
        $properties = [IntPtr]::Zero
        Wait-WindowClosed $preview.Id '#32768'
        Write-Output 'PROPERTIES native-dialog=visible temporary-file=verified'
    }

    $null = [FenceContextSmoke]::PostMessageW($fence, 0x007B, $fence, [IntPtr](-1))
    $popup = Wait-Handle { [FenceContextSmoke]::Find($preview.Id, '#32768', '') } 'keyboard file menu'
    $menu = Wait-Handle { [FenceContextSmoke]::Menu($popup) } 'keyboard menu HMENU'
    $null = Find-Position ([FenceContextSmoke]::Labels($menu)) '^(Properties|属性|內容)([(]|$)'
    $null = [FenceContextSmoke]::PostMessageW($fence, 0x001F, 0, 0)
    Wait-WindowClosed $preview.Id '#32768'
    if ([FenceContextSmoke]::Find(0, '#32770', $file) -ne [IntPtr]::Zero) { throw 'Cancel invoked Properties unexpectedly.' }
    Write-Output 'KEYBOARD native-menu=visible cancel=clean'

    $headerPoint = [FenceContextSmoke]::Packed($bounds.Left + [int](28 * $scale), $bounds.Top + [int](15 * $scale))
    $null = [FenceContextSmoke]::PostMessageW($fence, 0x007B, $fence, $headerPoint)
    $popup = Wait-Handle { [FenceContextSmoke]::Find($preview.Id, '#32768', '') } 'header popup'
    $menu = Wait-Handle { [FenceContextSmoke]::Menu($popup) } 'header menu HMENU'
    $null = Find-Position ([FenceContextSmoke]::Labels($menu)) '^视图$'
    $null = [FenceContextSmoke]::PostMessageW($fence, 0x001F, 0, 0)
    Wait-WindowClosed $preview.Id '#32768'
    if ((Get-FileHash -LiteralPath $filePath).Hash -ne $initialHash -or
        (Get-FileHash -LiteralPath $layoutPath).Hash -ne $initialLayout) {
        throw 'The test changed the original file or layout.'
    }
    Write-Output 'HEADER layout-menu=visible file-and-layout=unchanged'
}
finally {
    if ($properties -ne [IntPtr]::Zero) { $null = [FenceContextSmoke]::PostMessageW($properties, 0x0010, 0, 0) }
    if ($null -ne $preview) {
        if (!$preview.HasExited -and $fence -ne [IntPtr]::Zero) {
            $null = [FenceContextSmoke]::PostMessageW($fence, 0x001F, 0, 0)
            $null = [FenceContextSmoke]::PostMessageW($fence, 0x0010, 0, 0)
            $null = $preview.WaitForExit(3000)
        }
        if (!$preview.HasExited) { $preview.Kill(); $preview.WaitForExit() }
        $preview.Dispose()
    }
    if ($previousDpi -ne [IntPtr]::Zero) { $null = [FenceContextSmoke]::SetThreadDpiAwarenessContext($previousDpi) }
    Remove-Item -LiteralPath $sandbox.FullName -Recurse -Force
}
