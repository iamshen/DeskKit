param([Parameter(Mandatory)][string[]]$Exe, [int]$Rounds = 3)
$ErrorActionPreference = 'Stop'
Add-Type @"
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class DeskKitPreviewReady
{
    private delegate bool EnumWindow(IntPtr window, IntPtr data);
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32")] private static extern bool EnumWindows(EnumWindow callback, IntPtr data);
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32")] private static extern bool GetWindowRect(IntPtr window, out Rect rect);
    [DllImport("user32", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr window, StringBuilder value, int capacity);
    [DllImport("user32")] public static extern bool PostMessageW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    public static IntPtr Find(uint owner)
    {
        IntPtr result = IntPtr.Zero;
        var name = new StringBuilder(128);
        EnumWindows((IntPtr window, IntPtr _) =>
        {
            uint pid;
            Rect bounds;
            GetWindowThreadProcessId(window, out pid);
            if (pid != owner || !IsWindowVisible(window) ||
                !GetWindowRect(window, out bounds) || bounds.Right - bounds.Left <= 1 ||
                GetClassName(window, name, name.Capacity) == 0 || name.ToString() != "DeskKit.DesktopFence")
                return true;
            result = window;
            return false;
        }, IntPtr.Zero);
        return result;
    }
}
"@

$root = [IO.Directory]::CreateTempSubdirectory('DeskKit-preview-start-')
try {
    $profile = $root.CreateSubdirectory('profile')
    $files = $root.CreateSubdirectory('files')
    foreach ($n in 1..12) { [IO.File]::WriteAllText((Join-Path $files.FullName "$n.txt"), 'fixture') }
    $fence = @{id='docs'; title='样本'; rect=@{x=120;y=80;width=320;height=450};tabs=@(@{tab_id='files';target_path=$files.FullName;is_mapped_folder=$true})}
    @{version=2;displays=@(@{device_id='fixture';resolution=@{width=1920;height=1080};fences=@($fence)})} |
        ConvertTo-Json -Depth 12 | Set-Content (Join-Path $profile.FullName 'layout.json')
    foreach ($round in 1..$Rounds) {
        foreach ($path in $Exe) {
            $start = [Diagnostics.ProcessStartInfo]::new((Resolve-Path -LiteralPath $path).Path)
            $start.UseShellExecute = $false
            $start.ArgumentList.Add('--preview-fences')
            $start.ArgumentList.Add($profile.FullName)
            $watch = [Diagnostics.Stopwatch]::StartNew()
            $owner = [Diagnostics.Process]::Start($start)
            try {
                do {
                    $fenceWindow = [DeskKitPreviewReady]::Find($owner.Id)
                    if ($owner.HasExited -or $watch.ElapsedMilliseconds -gt 5000) { throw 'Preview did not show a fence.' }
                    if ($fenceWindow -eq [IntPtr]::Zero) { [Threading.Thread]::Sleep(2) }
                } while ($fenceWindow -eq [IntPtr]::Zero)
                $watch.Stop()
                "round=$round firstVisibleFenceMs=$($watch.Elapsed.TotalMilliseconds.ToString('F1')) binary=$($start.FileName)"
                if (![DeskKitPreviewReady]::PostMessageW($fenceWindow, 0x10, 0, 0) -or !$owner.WaitForExit(5000) -or $owner.ExitCode -ne 0) {
                    throw 'Preview did not close normally.'
                }
            } finally {
                if (!$owner.HasExited) { $owner.Kill(); $owner.WaitForExit() }
                $owner.Dispose()
            }
        }
    }
} finally { $root.Delete($true) }
