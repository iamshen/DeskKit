param(
    [string]$App = (Join-Path $PSScriptRoot '../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe'),
    [switch]$RequireHardware
)

$ErrorActionPreference = 'Stop'
$App = (Resolve-Path -LiteralPath $App).Path
if (-not ('FenceRenderSmoke' -as [type])) {
    Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class FenceRenderSmoke
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32")] public static extern IntPtr GetParent(IntPtr window);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr window, out Rect bounds);
    [DllImport("user32")] public static extern int GetDpiForWindow(IntPtr window);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32")] public static extern bool PostMessage(IntPtr window, uint id, IntPtr a, IntPtr b);
}
"@
}

function Assert-Rgba([byte[]]$Bytes, [int]$Width, [double]$Scale, [int]$X, [int]$Y, [int[]]$Expected) {
    $pos = 122 + ([int]($Y * $Scale) * $Width + [int]($X * $Scale)) * 4
    $actual = [int[]] @($Bytes[$pos + 2], $Bytes[$pos + 1], $Bytes[$pos], $Bytes[$pos + 3])
    for ($i = 0; $i -lt 4; $i++) {
        if ([math]::Abs($actual[$i] - $Expected[$i]) -gt 2) {
            throw "At ($X,$Y), expected $Expected and got $actual."
        }
    }
}

function Count-Foreground([byte[]]$Bytes, $Width, $Scale, $Left, $Top, $RegionWidth, $RegionHeight, [switch]$Icon) {
    $matches = 0
    for ($y = [int]($Top * $Scale); $y -lt ($Top + $RegionHeight) * $Scale; $y++) {
        for ($x = [int]($Left * $Scale); $x -lt ($Left + $RegionWidth) * $Scale; $x++) {
            $pos = 122 + ($y * $Width + $x) * 4
            $b, $g, $r, $a = $Bytes[$pos], $Bytes[$pos + 1], $Bytes[$pos + 2], $Bytes[$pos + 3]
            if ($Icon) {
                if ($r -gt 200 -and $g -gt 130 -and $b -lt 125 -and $a -gt 200) { $matches++ }
            } elseif ($a -gt 230 -and (($r -ge 228 -and $r -le 246 -and $g -ge 232 -and $g -le 246) -or
                ($r -ge 25 -and $r -le 55 -and $g -ge 30 -and $g -le 65))) { $matches++ }
        }
    }
    return $matches
}

function Test-Preview($Case, $Theme, $Opacity, [switch]$List, [int[]]$Body, [int[]]$Header) {
    $frame = Join-Path $scratch "$Case.bmp"
    $stdout = Join-Path $scratch "$Case.txt"
    $arguments = '--preview-folder "{0}" {1}' -f $source, $Theme
    if ($null -ne $Opacity) { $arguments += " $Opacity" }
    if ($List) { $arguments += ' list' }
    $arguments += ' "--frame={0}"' -f $frame

    $proc = Start-Process -FilePath $App -WorkingDirectory $scratch -ArgumentList $arguments -PassThru -RedirectStandardOutput $stdout
    try {
        $null = $proc.Handle
        $deadline = [Diagnostics.Stopwatch]::StartNew()
        do {
            $window = [FenceRenderSmoke]::FindWindow('DeskKit.DesktopFence', $title)
            if ($window -ne [IntPtr]::Zero -and [FenceRenderSmoke]::IsWindowVisible($window) -and
                (Test-Path -LiteralPath $frame) -and (Get-Item -LiteralPath $stdout).Length -gt 0) { break }
            if ($proc.HasExited) { throw "$Case preview exited $($proc.ExitCode)." }
            Start-Sleep -Milliseconds 30
        } while ($deadline.ElapsedMilliseconds -lt 5000)
        if ($window -eq [IntPtr]::Zero -or ![FenceRenderSmoke]::IsWindowVisible($window)) { throw "$Case has no visible window." }
        $owner = [uint32]0
        [FenceRenderSmoke]::GetWindowThreadProcessId($window, [ref]$owner) | Out-Null
        if ($owner -ne $proc.Id -or [FenceRenderSmoke]::GetParent($window) -ne [IntPtr]::Zero) {
            throw "$Case preview was not independent of the desktop shell."
        }

        $bounds = [FenceRenderSmoke+Rect]::new()
        if (![FenceRenderSmoke]::GetWindowRect($window, [ref]$bounds)) { throw "$Case has no window geometry." }
        $dpi = [FenceRenderSmoke]::GetDpiForWindow($window)
        $scale = $dpi / 96.0
        $width = $bounds.Right - $bounds.Left
        $height = $bounds.Bottom - $bounds.Top
        if ($dpi -le 0 -or $width -ne [math]::Round(392 * $scale) -or $height -ne [math]::Round(312 * $scale)) {
            throw "$Case window dimensions do not match its actual DPI."
        }

        $pixels = [IO.File]::ReadAllBytes($frame)
        if ($pixels.Length -ne (122 + $width * $height * 4) -or [BitConverter]::ToInt32($pixels, 10) -ne 122) {
            throw "$Case did not capture the complete native render buffer."
        }
        Assert-Rgba $pixels $width $scale 0 0 @(0, 0, 0, 0)
        Assert-Rgba $pixels $width $scale 370 16 $Header
        Assert-Rgba $pixels $width $scale 370 260 $Body
        if ($List) {
            $icon = Count-Foreground $pixels $width $scale 8 44 32 32 -Icon
            $text = Count-Foreground $pixels $width $scale 48 45 75 30
        } else {
            $icon = Count-Foreground $pixels $width $scale 30 48 32 32 -Icon
            $text = Count-Foreground $pixels $width $scale 8 84 75 28
        }
        if ($icon -lt 100 -or $text -lt 20) { throw "$Case folder icon or name missing. icon=$icon text=$text" }

        $diagnostic = Get-Content -LiteralPath $stdout
        if ($RequireHardware -and $diagnostic -notmatch 'hardware=True') { throw "$Case did not use the Direct2D hardware target." }
        $posted = [FenceRenderSmoke]::PostMessage($window, 0x0010, 0, 0)
        $ended = $proc.WaitForExit(3000)
        if (!$posted -or !$ended -or $proc.ExitCode -ne 0) {
            throw "$Case preview did not close normally. posted=$posted ended=$ended exit=$($proc.ExitCode)."
        }
        "$Case dpi=$dpi pixels=$width x $height $diagnostic folderPixels=$icon textPixels=$text exit=0"
    } finally {
        if (!$proc.HasExited) { $proc.Kill(); $proc.WaitForExit() }
        $proc.Dispose()
    }
}

$scratch = Join-Path ([IO.Path]::GetTempPath()) ('DeskKitFenceRender-' + [Guid]::NewGuid().ToString('N'))
$title = '格子验收-' + [Guid]::NewGuid().ToString('N').Substring(0, 8)
$source = Join-Path $scratch $title
$originalDpi = [FenceRenderSmoke]::SetThreadDpiAwarenessContext(-4)
if ($originalDpi -eq [IntPtr]::Zero) { throw 'Cannot acquire Per-Monitor V2 DPI context.' }
try {
    New-Item -ItemType Directory -Path (Join-Path $source 'A 文件夹') -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $source 'B 在图标下换行及截断的测试文件名.txt') -Value 'DeskKit'
    Test-Preview 'light' 'Light' $null -Body @(247, 249, 252, 178) -Header @(255, 255, 255, 209)
    Test-Preview 'dark' 'Dark' $null -Body @(24, 26, 31, 158) -Header @(16, 18, 22, 189)
    Test-Preview 'transparent' 'Light' '0' -Body @(0, 0, 0, 0) -Header @(0, 0, 0, 0)
    Test-Preview 'opaque-list' 'Light' '1' -List -Body @(247, 249, 252, 255) -Header @(255, 255, 255, 255)
} finally {
    [FenceRenderSmoke]::SetThreadDpiAwarenessContext($originalDpi) | Out-Null
    if ((Test-Path -LiteralPath $scratch) -and (Get-Item -LiteralPath $scratch).FullName -eq $scratch) {
        Remove-Item -LiteralPath $scratch -Recurse -Force
    }
}
