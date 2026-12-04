param(
    [string]$App = (Join-Path $PSScriptRoot '../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe'),
    [string]$Baseline,
    [ValidateRange(1, 10)][int]$Runs = 3
)

$ErrorActionPreference = 'Stop'
$App = (Resolve-Path -LiteralPath $App).Path
if ($Baseline) { $Baseline = (Resolve-Path -LiteralPath $Baseline).Path }
if (-not ('FenceIdleSmoke' -as [type])) {
    Add-Type @"
using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

public static class FenceIdleSmoke
{
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left,Top,Right,Bottom; }
    [DllImport("user32", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string cls,string title);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h,out Rect bounds);
    [DllImport("user32")] public static extern int GetDpiForWindow(IntPtr h);
    [DllImport("user32")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32")] public static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
    [DllImport("user32")] private static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);
    [DllImport("user32")] private static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32")] private static extern int ReleaseDC(IntPtr h,IntPtr dc);
    [DllImport("gdi32")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32")] private static extern IntPtr CreateCompatibleBitmap(IntPtr dc,int width,int height);
    [DllImport("gdi32")] private static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32")] private static extern int GetBitmapBits(IntPtr bitmap,int count,byte[] bytes);

    public static string Capture(IntPtr h)
    {
        Rect bounds;
        if (!GetWindowRect(h,out bounds)) throw new InvalidOperationException("Missing HWND bounds.");
        int width=bounds.Right-bounds.Left, height=bounds.Bottom-bounds.Top;
        IntPtr screen=GetDC(IntPtr.Zero);
        IntPtr memory=CreateCompatibleDC(screen);
        IntPtr bitmap=CreateCompatibleBitmap(screen,width,height);
        IntPtr old=SelectObject(memory,bitmap);
        try {
            var bytes=new byte[width*height*4];
            if (!PrintWindow(h,memory,2) || GetBitmapBits(bitmap,bytes.Length,bytes)!=bytes.Length)
                throw new InvalidOperationException("Cannot read the presented preview.");
            using (var hash=SHA256.Create()) return Convert.ToBase64String(hash.ComputeHash(bytes));
        } finally {
            SelectObject(memory,old); DeleteObject(bitmap); DeleteDC(memory); ReleaseDC(IntPtr.Zero,screen);
        }
    }
}
"@
}

function Sample([string]$Exe, [string]$Version, [string]$Folder, [int]$Run, [switch]$Interact) {
    $title = Split-Path $Folder -Leaf
    $out = Join-Path $scratch "$Version-$title-$Run.txt"
    $launched = [Diagnostics.Stopwatch]::StartNew()
    $proc = Start-Process -FilePath $Exe -ArgumentList ('--preview-folder "{0}" Light' -f $Folder) -PassThru -RedirectStandardOutput $out
    try {
        $null = $proc.Handle
        do {
            $window = [FenceIdleSmoke]::FindWindow('DeskKit.DesktopFence',$title)
            if ($window -ne [IntPtr]::Zero -and [FenceIdleSmoke]::IsWindowVisible($window) -and (Get-Item -LiteralPath $out).Length -gt 0) { break }
            if ($proc.HasExited) { throw 'Preview exited before presenting.' }
            Start-Sleep -Milliseconds 10
        } while ($launched.ElapsedMilliseconds -lt 4000)
        if ($window -eq [IntPtr]::Zero -or ![FenceIdleSmoke]::IsWindowVisible($window)) { throw 'Preview HWND missing.' }
        $visibleMs = $launched.ElapsedMilliseconds
        $log = Get-Content -LiteralPath $out
        if ($log -notmatch 'hardware=True') { throw 'Required Direct2D hardware target missing.' }

        Start-Sleep -Milliseconds 2000
        $proc.Refresh()
        $before = $proc.WorkingSet64
        $privateBefore = $proc.PrivateMemorySize64
        $redrawMs = 0
        if ($Interact) {
            $image = [FenceIdleSmoke]::Capture($window)
            $dpi = [FenceIdleSmoke]::GetDpiForWindow($window)
            $xy = ([int](65 * $dpi / 96) -shl 16) -bor [int](44 * $dpi / 96)
            $redraw = [Diagnostics.Stopwatch]::StartNew()
            if (![FenceIdleSmoke]::PostMessage($window,0x0201,0,$xy)) { throw 'Cannot select the first item.' }
            do {
                $changed = [FenceIdleSmoke]::Capture($window) -ne $image
                if ($changed) {break}
                Start-Sleep -Milliseconds 10
            } while ($redraw.ElapsedMilliseconds -lt 2000)
            if (!$changed) { throw 'Selected item did not redraw after idle.' }
            $redrawMs = $redraw.ElapsedMilliseconds
        }
        Start-Sleep -Milliseconds 3000
        $proc.Refresh()
        $after = $proc.WorkingSet64
        $privateAfter = $proc.PrivateMemorySize64
        $children = @(Get-CimInstance Win32_Process -Filter ("ParentProcessId={0}" -f $proc.Id)).Count
        if ($children -ne 0) { throw 'An icon process remained after the idle interval.' }
        "$Version $title run=$Run startup_ms=$visibleMs redraw_ms=$redrawMs ws_before=$before private_before=$privateBefore ws_after=$after private_after=$privateAfter children=$children"
        if ($Version -eq 'new' -and ($before -gt 25000000 -or $after -gt 25000000)) { throw 'Preview exceeds the 25 MB idle threshold.' }
        if (![FenceIdleSmoke]::PostMessage($window,0x0010,0,0) -or !$proc.WaitForExit(2000) -or $proc.ExitCode -ne 0) {
            throw 'Preview did not close normally.'
        }
    } finally {
        if (!$proc.HasExited) { $proc.Kill(); $proc.WaitForExit() }
        $proc.Dispose()
    }
}

$scratch = Join-Path ([IO.Path]::GetTempPath()) ('DeskKitFenceIdle-' + [Guid]::NewGuid().ToString('N'))
$suffix = [Guid]::NewGuid().ToString('N').Substring(0,8)
$empty = Join-Path $scratch "empty-$suffix"
$populated = Join-Path $scratch "mixed-$suffix"
$workDpi = [FenceIdleSmoke]::SetThreadDpiAwarenessContext(-4)
if ($workDpi -eq [IntPtr]::Zero) { throw 'Cannot set the instrument DPI context.' }
try {
    New-Item -ItemType Directory -Path $empty,(Join-Path $populated '00-folder') -Force | Out-Null
    1..12 | ForEach-Object { 'DeskKit fixture' | Set-Content -LiteralPath (Join-Path $populated ("file-{0}.txt" -f $_)) }
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut((Join-Path $populated 'zz-editor.lnk'))
    $shortcut.TargetPath = Join-Path $env:WINDIR 'System32/notepad.exe'
    $shortcut.Save()
    [Runtime.InteropServices.Marshal]::FinalReleaseComObject($shortcut) | Out-Null
    [Runtime.InteropServices.Marshal]::FinalReleaseComObject($shell) | Out-Null

    foreach ($run in 1..$Runs) {
        if ($Baseline) {
            Sample $Baseline 'base' $empty $run
            Sample $Baseline 'base' $populated $run -Interact
        }
        Sample $App 'new' $empty $run
        Sample $App 'new' $populated $run -Interact
    }
} finally {
    [FenceIdleSmoke]::SetThreadDpiAwarenessContext($workDpi) | Out-Null
    if ((Test-Path -LiteralPath $scratch) -and (Get-Item -LiteralPath $scratch).FullName -eq $scratch) {
        Remove-Item -LiteralPath $scratch -Recurse -Force
    }
}
