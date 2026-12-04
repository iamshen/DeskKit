param([switch]$OfflineDisplay, [string]$Exe = "$PSScriptRoot/../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe")

$ErrorActionPreference = 'Stop'
$app = (Resolve-Path -LiteralPath $Exe).Path
Add-Type @'
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class FenceTabsSmoke {
 public struct Rect { public int Left, Top, Right, Bottom; }
 [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
 public struct Monitor {
  public int Size; public Rect Screen, Work; public uint Flags;
  [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string Device;
 }
 public delegate bool Visitor(IntPtr window, IntPtr argument);
 [DllImport("user32")] static extern bool EnumWindows(Visitor visit, IntPtr argument);
 [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
 [DllImport("user32", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder value, int max);
 [DllImport("user32", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr window, StringBuilder value, int max);
 [DllImport("user32")] static extern IntPtr MonitorFromPoint(long point, uint flags);
 [DllImport("user32", CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor, ref Monitor info);
 [DllImport("user32")] public static extern uint GetDpiForWindow(IntPtr window);
 [DllImport("user32")] public static extern bool GetWindowRect(IntPtr window, out Rect bounds);
 [DllImport("user32")] static extern bool IsWindowVisible(IntPtr window);
 [DllImport("user32")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 [DllImport("user32")] public static extern bool PostMessageW(IntPtr window, uint message, IntPtr key, IntPtr parameter);
 [DllImport("user32")] static extern IntPtr SendMessageW(IntPtr window, uint message, IntPtr key, IntPtr parameter);
 public static IntPtr EnablePhysicalCoordinates() { return SetThreadDpiAwarenessContext(new IntPtr(-4)); }
 public static void RestoreCoordinates(IntPtr previous) { if (previous != IntPtr.Zero) SetThreadDpiAwarenessContext(previous); }
 public static Monitor Primary() {
  Monitor info = new Monitor { Size=Marshal.SizeOf(typeof(Monitor)) };
  if (!GetMonitorInfo(MonitorFromPoint(0, 1), ref info)) throw new InvalidOperationException("No primary monitor.");
  return info;
 }
 public static IntPtr Find(uint pid, string title) {
  IntPtr found = IntPtr.Zero;
  EnumWindows((window, _) => {
   uint owner; GetWindowThreadProcessId(window, out owner);
   if (owner != pid) return true;
   var buffer = new StringBuilder(256);
   GetClassName(window, buffer, buffer.Capacity);
   if (buffer.ToString() != "DeskKit.DesktopFence") return true;
   GetWindowText(window, buffer, buffer.Capacity);
   string name = buffer.ToString();
   if (name.Length > 1 && name[0] == '\u2197' && name[1] == ' ') name = name.Substring(2);
   if (!name.StartsWith(title, StringComparison.Ordinal)) return true;
   Rect bounds;
   if (!IsWindowVisible(window) || !GetWindowRect(window, out bounds) || bounds.Right - bounds.Left <= 1) return true;
   found=window; return false;
  }, IntPtr.Zero);
  return found;
 }
 public static void Mouse(IntPtr window, uint message, int x, int y) {
  SendMessageW(window, message, message == 0x202 ? IntPtr.Zero : new IntPtr(1),
      new IntPtr((long)((uint)(ushort)x | ((uint)(ushort)y << 16))));
 }
 public static void Cancel(IntPtr window) { SendMessageW(window, 0x1F, IntPtr.Zero, IntPtr.Zero); }
}
'@

function Wait-Until([scriptblock]$Condition, [string]$Description) {
    $deadline = [DateTime]::UtcNow.AddSeconds(6)
    do {
        $result = & $Condition
        if ($result -and ($result -isnot [IntPtr] -or $result -ne [IntPtr]::Zero)) { return $result }
        Start-Sleep -Milliseconds 50
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Timed out waiting for $Description."
}

function Get-WindowBounds([IntPtr]$Window) {
    $bounds = [FenceTabsSmoke+Rect]::new()
    if (![FenceTabsSmoke]::GetWindowRect($Window, [ref]$bounds)) { throw 'The fence HWND is unavailable.' }
    return $bounds
}

function Send-Mouse([IntPtr]$Window, [uint32]$Message, [int]$X, [int]$Y) {
    [FenceTabsSmoke]::Mouse($Window, $Message, $X, $Y)
}

function Start-Preview {
    $startup = [Diagnostics.ProcessStartInfo]::new($app)
    $startup.UseShellExecute = $false
    $startup.CreateNoWindow = $true
    $startup.ArgumentList.Add('--preview-fences')
    $startup.ArgumentList.Add($sandbox.FullName)
    return [Diagnostics.Process]::Start($startup)
}

function Stop-Preview($Process, [IntPtr]$Window = [IntPtr]::Zero) {
    if (!$Process.HasExited -and $Window -ne [IntPtr]::Zero) {
        $null = [FenceTabsSmoke]::PostMessageW($Window, 0x10, 0, 0)
        $null = $Process.WaitForExit(3000)
    }
    if (!$Process.HasExited) { $Process.Kill(); $Process.WaitForExit() }
    $Process.Dispose()
}

$oldContext = [FenceTabsSmoke]::EnablePhysicalCoordinates()
$sandbox = [IO.Directory]::CreateTempSubdirectory('deskkit-fence-tabs-')
$tmp = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath([IO.Path]::GetTempPath()))
if ($sandbox.Parent.FullName -ne $tmp -or !$sandbox.Name.StartsWith('deskkit-fence-tabs-')) {
    throw "Unexpected smoke directory $($sandbox.FullName)."
}

$preview = $null
$targetWindow = [IntPtr]::Zero
try {
    $monitor = [FenceTabsSmoke]::Primary()
    $left = $sandbox.CreateSubdirectory('Left').FullName
    $right = $sandbox.CreateSubdirectory('Right').FullName
    Set-Content -LiteralPath (Join-Path $left 'left-file.txt') -Value left
    Set-Content -LiteralPath (Join-Path $right 'right-file.txt') -Value right
    $layoutPath = Join-Path $sandbox.FullName 'layout.json'
    @{
        version = 2
        displays = @(@{
            device_id = if ($OfflineDisplay) { 'OfflineTabsFixture' } else { $monitor.Device }
            resolution = @{ width = $monitor.Screen.Right - $monitor.Screen.Left; height = $monitor.Screen.Bottom - $monitor.Screen.Top }
            dpi_scale = 1
            fences = @(
                @{ id = 'left'; title = 'Left smoke'; rect = @{ x = 70; y = 90; width = 300; height = 250 };
                    tabs = @(@{ tab_id = 'left-files'; name = 'Left smoke'; target_path = $left; is_mapped_folder = $true; custom = 23 }) },
                @{ id = 'right'; title = 'Right smoke'; rect = @{ x = 460; y = 90; width = 300; height = 250 };
                    tabs = @(@{ tab_id = 'right-files'; name = 'Right smoke'; target_path = $right; is_mapped_folder = $true }) }
            )
        })
    } | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $layoutPath -Encoding utf8NoBOM

    $preview = Start-Preview
    $sourceWindow = Wait-Until { [FenceTabsSmoke]::Find($preview.Id, 'Left smoke') } 'source fence'
    $targetWindow = Wait-Until { [FenceTabsSmoke]::Find($preview.Id, 'Right smoke') } 'target fence'
    $scale = [FenceTabsSmoke]::GetDpiForWindow($sourceWindow) / 96.0
    $initial = Get-WindowBounds $sourceWindow
    $target = Get-WindowBounds $targetWindow
    $releaseX = $target.Left + [int](110 * $scale)
    $releaseY = $target.Top + [int](16 * $scale)
    Send-Mouse $sourceWindow 0x201 ([int](110 * $scale)) ([int](16 * $scale))
    Send-Mouse $sourceWindow 0x200 ($releaseX - $initial.Left) ($releaseY - $initial.Top)
    $moved = Get-WindowBounds $sourceWindow
    Send-Mouse $sourceWindow 0x202 ($releaseX - $moved.Left) ($releaseY - $moved.Top)

    $null = Wait-Until {
        $current = Get-Content -LiteralPath $layoutPath -Raw | ConvertFrom-Json
        @($current.displays[0].fences).Count -eq 1 -and @($current.displays[0].fences[0].tabs).Count -eq 2
    } 'merged tabs on disk'
    $targetWindow = Wait-Until { [FenceTabsSmoke]::Find($preview.Id, 'Right smoke') } 'merged native window'
    if ([FenceTabsSmoke]::Find($preview.Id, 'Left smoke') -ne [IntPtr]::Zero) { throw 'Merged source remained as a separate window.' }
    Write-Output 'MERGE native=1 source-paths=2'

    $bounds = Get-WindowBounds $targetWindow
    $tabX = [int](($bounds.Right - $bounds.Left) * 0.75)
    $tabY = [int](48 * $scale)
    Send-Mouse $targetWindow 0x201 $tabX $tabY
    Send-Mouse $targetWindow 0x202 $tabX $tabY
    $null = Wait-Until {
        $current = Get-Content -LiteralPath $layoutPath -Raw | ConvertFrom-Json
        $current.displays[0].fences[0].active_tab_id -eq 'left-files'
    } 'selected mapped tab on disk'
    $activeTitle = 'Right smoke ' + [char]0xB7 + ' Left smoke'
    $targetWindow = Wait-Until { [FenceTabsSmoke]::Find($preview.Id, $activeTitle) } 'selected tab in the native window name'
    Stop-Preview $preview $targetWindow
    $preview = $null
    $targetWindow = [IntPtr]::Zero

    $preview = Start-Preview
    $targetWindow = Wait-Until { [FenceTabsSmoke]::Find($preview.Id, $activeTitle) } 'reloaded native active tab'
    $reloaded = Get-Content -LiteralPath $layoutPath -Raw | ConvertFrom-Json
    if ($reloaded.displays[0].fences[0].active_tab_id -ne 'left-files') { throw 'Selected tab did not survive reload.' }
    Write-Output 'SWITCH active=left-files restart=verified'

    $beforeCancel = (Get-FileHash -LiteralPath $layoutPath).Hash
    Send-Mouse $targetWindow 0x201 $tabX $tabY
    Send-Mouse $targetWindow 0x200 $tabX ([int](300 * $scale))
    [FenceTabsSmoke]::Cancel($targetWindow)
    Send-Mouse $targetWindow 0x202 $tabX ([int](300 * $scale))
    if ((Get-FileHash -LiteralPath $layoutPath).Hash -ne $beforeCancel) { throw 'Canceled tab drag changed the saved layout.' }
    Write-Output 'CANCEL layout=unchanged'

    Send-Mouse $targetWindow 0x201 $tabX $tabY
    Send-Mouse $targetWindow 0x200 $tabX ([int](300 * $scale))
    Send-Mouse $targetWindow 0x202 $tabX ([int](300 * $scale))
    $null = Wait-Until {
        $current = Get-Content -LiteralPath $layoutPath -Raw | ConvertFrom-Json
        @($current.displays | ForEach-Object { $_.fences } | Where-Object { $_ }).Count -eq 2
    } 'detached fence on disk'
    $null = Wait-Until { [FenceTabsSmoke]::Find($preview.Id, 'Left smoke') } 'detached native window'
    $targetWindow = [FenceTabsSmoke]::Find($preview.Id, 'Right smoke')
    $saved = Get-Content -LiteralPath $layoutPath -Raw | ConvertFrom-Json
    $destination = $saved.displays | Where-Object device_id -EQ $monitor.Device
    $detached = $destination.fences | Where-Object id -EQ 'left'
    if ($OfflineDisplay) {
        $original = $saved.displays | Where-Object device_id -EQ 'OfflineTabsFixture'
        if ($original.fences.Count -ne 1 -or $original.fences[0].id -ne 'right' -or $destination.fences.Count -ne 1) {
            throw 'Detached tab did not move from its stored snapshot to the drop monitor.'
        }
    }
    if ($detached.tabs[0].target_path -ne $left -or $detached.tabs[0].custom -ne 23 -or
        !(Test-Path -LiteralPath (Join-Path $left 'left-file.txt')) -or !(Test-Path -LiteralPath (Join-Path $right 'right-file.txt'))) {
        throw 'Detaching did not preserve both mapped folders and their data.'
    }
    Write-Output 'DETACH native=2 origin=left original-files=preserved'
}
finally {
    if ($null -ne $preview) { Stop-Preview $preview $targetWindow }
    [FenceTabsSmoke]::RestoreCoordinates($oldContext)
    Remove-Item -LiteralPath $sandbox.FullName -Recurse -Force
}
