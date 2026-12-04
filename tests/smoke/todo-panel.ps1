param([string]$Executable = "$PSScriptRoot/../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName Accessibility, System.Drawing
Add-Type -ReferencedAssemblies Accessibility, System.Drawing @'
using System;
using System.Drawing;
using System.Runtime.InteropServices;

public static class TodoWindow
{
    [DllImport("user32", CharSet=CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string type, string title);
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32")] public static extern IntPtr GetDlgItem(IntPtr window, int id);
    [DllImport("user32")] public static extern bool IsWindow(IntPtr window);
    [DllImport("user32")] public static extern bool PostMessage(IntPtr window, uint message, IntPtr wp, IntPtr lp);
    [DllImport("user32", CharSet=CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wp, IntPtr lp);
    [DllImport("user32", EntryPoint="SendMessageW", CharSet=CharSet.Unicode)] public static extern IntPtr Text(IntPtr window, uint message, IntPtr wp, string text);
    [DllImport("user32", SetLastError=true)] private static extern bool PrintWindow(IntPtr hwnd, IntPtr dc, uint flags);
    [DllImport("user32")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect bounds);
    [DllImport("user32")] private static extern bool ClientToScreen(IntPtr hwnd, ref Point point);
    [DllImport("user32")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("oleacc")] private static extern int AccessibleObjectFromWindow(IntPtr window, uint obj, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out Accessibility.IAccessible accessible);

    public static IntPtr Find(uint process, string type, string title)
    {
        IntPtr window = IntPtr.Zero;
        while ((window = FindWindowEx(IntPtr.Zero, window, type, String.IsNullOrEmpty(title) ? null : title)) != IntPtr.Zero)
        {
            uint owner;
            if (GetWindowThreadProcessId(window, out owner) != 0 && owner == process) return window;
        }
        return IntPtr.Zero;
    }

    public static string Name(IntPtr window, int child)
    {
        var iid = typeof(Accessibility.IAccessible).GUID;
        Accessibility.IAccessible accessible;
        Marshal.ThrowExceptionForHR(AccessibleObjectFromWindow(window, unchecked((uint)-4), ref iid, out accessible));
        try { return accessible.get_accName(child); }
        finally { Marshal.ReleaseComObject(accessible); }
    }

    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }

    public static Bitmap Capture(IntPtr window, IntPtr list, int width, int height)
    {
        Rect bounds;
        var origin = new Point();
        if (!GetWindowRect(window, out bounds) || !ClientToScreen(list, ref origin))
            throw new InvalidOperationException("Cannot locate list client area");
        using (var bitmap = new Bitmap(bounds.R - bounds.L, bounds.B - bounds.T, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
        using (var graphics = Graphics.FromImage(bitmap))
        {
            IntPtr dc = graphics.GetHdc();
            try
            {
                if (!PrintWindow(window, dc, 0))
                    throw new System.ComponentModel.Win32Exception();
            }
            finally { graphics.ReleaseHdc(dc); }
            return bitmap.Clone(new Rectangle(origin.X - bounds.L, origin.Y - bounds.T, width, height), bitmap.PixelFormat);
        }
    }
}
'@

$executablePath = (Resolve-Path -LiteralPath $Executable).Path
$tempPath = Join-Path ([IO.Path]::GetTempPath()) ('DeskKit-todo-ui-' + [Guid]::NewGuid().ToString('N'))
$title = '待办'
$pending = '未完成：'
$completed = '已完成：'
$process = $null

function Find-OwnedWindow($type, $caption) {
    for ($attempt = 0; $attempt -lt 100; $attempt++) {
        $handle = [TodoWindow]::Find($process.Id, $type, $caption)
        if ($handle -ne 0) { return $handle }
        if ($process.HasExited) { throw "Preview exited with $($process.ExitCode)" }
        Start-Sleep -Milliseconds 30
    }
    throw "Window not found in preview process: $type $caption"
}

function Open-Panel {
    if (![TodoWindow]::PostMessage($tray, 0x111, [IntPtr]7, [IntPtr]::Zero)) { throw 'Could not invoke tray command' }
    Find-OwnedWindow '#32770' $title
}

function Close-Panel($window) {
    [void][TodoWindow]::SendMessage($window, 0x10, [IntPtr]::Zero, [IntPtr]::Zero)
    if ([TodoWindow]::IsWindow($window)) { throw 'Todo window survived close' }
}

function Stop-Preview {
    [void][TodoWindow]::PostMessage($tray, 0x111, [IntPtr]2, [IntPtr]::Zero)
    if (!$process.WaitForExit(3000) -or $process.ExitCode -ne 0) { throw 'Preview did not exit normally' }
}

function Assert-Row($list, $child, $expected) {
    $name = [TodoWindow]::Name($list, $child)
    if ($name -cne $expected) { throw "Row $child was '$name', expected '$expected'" }
}

try {
    [void][TodoWindow]::SetThreadDpiAwarenessContext([IntPtr](-4))
    $process = Start-Process -FilePath $executablePath -ArgumentList '--preview-todos', ('"' + $tempPath + '"') -PassThru
    $tray = Find-OwnedWindow 'DeskKit.Tray' $null
    if (Test-Path -LiteralPath $tempPath) { throw 'Opening the host allocated the todo database' }
    $window = Open-Panel
    $input = [TodoWindow]::GetDlgItem($window, 102)
    $list = [TodoWindow]::GetDlgItem($window, 104)
    Assert-Row $input 0 '新建待办'
    Assert-Row $list 0 '待办清单'

    foreach ($task in @('Same title', 'Same title')) {
        [void][TodoWindow]::Text($input, 0xC, [IntPtr]::Zero, $task)
        [void][TodoWindow]::SendMessage($input, 0x102, [IntPtr]13, [IntPtr]::Zero)
    }
    if ([TodoWindow]::SendMessage($list, 0x18B, [IntPtr]::Zero, [IntPtr]::Zero) -ne [IntPtr]2) { throw 'Enter did not add two rows' }
    Assert-Row $list 1 ($pending + 'Same title')
    Assert-Row $list 2 ($pending + 'Same title')
    $rowHeight = [TodoWindow]::SendMessage($list, 0x1A1, [IntPtr]::Zero, [IntPtr]::Zero).ToInt32()
    $first = [IntPtr]((8 -shl 16) -bor 16)
    [void][TodoWindow]::SendMessage($list, 0x201, [IntPtr]1, $first)
    [void][TodoWindow]::SendMessage($list, 0x202, [IntPtr]::Zero, $first)
    Assert-Row $list 1 ($pending + 'Same title')
    Assert-Row $list 2 ($completed + 'Same title')
    [void][TodoWindow]::SendMessage($list, 0x100, [IntPtr]32, [IntPtr]1)
    Assert-Row $list 2 ($pending + 'Same title')
    [void][TodoWindow]::SendMessage($list, 0x100, [IntPtr]32, [IntPtr]1)
    Assert-Row $list 2 ($completed + 'Same title')

    Close-Panel $window
    $window = Open-Panel
    $list = [TodoWindow]::GetDlgItem($window, 104)
    Assert-Row $list 2 ($completed + 'Same title')
    Stop-Preview

    $process = Start-Process -FilePath $executablePath -ArgumentList '--preview-todos', ('"' + $tempPath + '"') -PassThru
    $tray = Find-OwnedWindow 'DeskKit.Tray' $null
    $window = Open-Panel
    $list = [TodoWindow]::GetDlgItem($window, 104)
    Assert-Row $list 1 ($pending + 'Same title')
    Assert-Row $list 2 ($completed + 'Same title')
    Start-Sleep -Milliseconds 200
    $width = [int](5.5 * $rowHeight)
    $bitmap = [TodoWindow]::Capture($window, $list, $width, 2 * $rowHeight)
    try {
        $pendingGreen = 0
        $completedGreen = 0
        $pendingContrast = 0
        $completedContrast = 0
        $strikeExtension = 0
        for ($y = 0; $y -lt $rowHeight; $y++) {
            $extended = 0
            $background = $bitmap.GetPixel($width - 1, $y).R
            for ($x = 0; $x -lt $width - 2; $x++) {
                $a = $bitmap.GetPixel($x, $y)
                $b = $bitmap.GetPixel($x, $rowHeight + $y)
                if ($a.G -gt ($a.R + 40) -and $a.G -gt ($a.B + 10)) { $pendingGreen++ }
                if ($b.G -gt ($b.R + 40) -and $b.G -gt ($b.B + 10)) { $completedGreen++ }
                if ($x -lt $rowHeight) { continue }
                $pendingContrast = [Math]::Max($pendingContrast, [Math]::Abs($background - $a.R))
                $completedContrast = [Math]::Max($completedContrast, [Math]::Abs($background - $b.R))
                if ([Math]::Abs($background - $a.R) -lt 10 -and [Math]::Abs($background - $b.R) -gt 45) { $extended++ }
            }
            $strikeExtension = [Math]::Max($strikeExtension, $extended)
        }
        $ratio = $completedContrast / [Math]::Max(1, $pendingContrast)
        if ($pendingGreen -ne 0 -or $completedGreen -lt 5 -or $ratio -lt .45 -or $ratio -gt .7 -or $strikeExtension -lt 8) {
            throw "Drawn row check failed: green=$pendingGreen/$completedGreen contrast=$ratio strikePixels=$strikeExtension"
        }
        "Rendered green pixels=$pendingGreen/$completedGreen, completed foreground contrast ratio=$ratio, strike pixels in glyph gaps=$strikeExtension"
    } finally { $bitmap.Dispose() }
    Stop-Preview
    'tray, accessible input/list/rows, Enter, click, Space, completion ordering, close/reopen and process restart passed'
} finally {
    if ($null -ne $process -and !$process.HasExited) { Stop-Process -Id $process.Id -Force }
    if (Test-Path -LiteralPath $tempPath) {
        [System.IO.File]::Delete((Join-Path $tempPath 'deskkit.db'))
        [System.IO.Directory]::Delete($tempPath)
    }
}
