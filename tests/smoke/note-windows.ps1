param([string]$Executable = "$PSScriptRoot/../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName Accessibility, System.Drawing, System.Windows.Forms
Add-Type -ReferencedAssemblies Accessibility, System.Drawing @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

public static class NoteSmoke
{
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [DllImport("user32", CharSet=CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string type, string title);
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32")] public static extern IntPtr GetDlgItem(IntPtr window, int id);
    [DllImport("user32")] public static extern bool IsWindow(IntPtr window);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr window, out Rect bounds);
    [DllImport("user32")] public static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32")] public static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32")] public static extern bool PostMessage(IntPtr window, uint message, IntPtr wp, IntPtr lp);
    [DllImport("user32", CharSet=CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wp, IntPtr lp);
    [DllImport("user32", EntryPoint="SendMessageW", CharSet=CharSet.Unicode)] public static extern IntPtr SetText(IntPtr window, uint message, IntPtr wp, string text);
    [DllImport("user32", EntryPoint="SendMessageW", CharSet=CharSet.Unicode)] private static extern IntPtr ReadText(IntPtr window, uint message, IntPtr size, StringBuilder text);
    [DllImport("user32")] private static extern bool PrintWindow(IntPtr hwnd, IntPtr dc, uint flags);
    [DllImport("user32")] private static extern bool ClientToScreen(IntPtr hwnd, ref Point point);
    [DllImport("user32")] private static extern bool GetClientRect(IntPtr hwnd, out Rect bounds);
    [DllImport("oleacc")] private static extern int AccessibleObjectFromWindow(IntPtr window, uint obj, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out Accessibility.IAccessible accessible);

    public static IntPtr[] Find(uint process, string type)
    {
        var matches = new List<IntPtr>();
        IntPtr window = IntPtr.Zero;
        while ((window = FindWindowEx(IntPtr.Zero, window, type, null)) != IntPtr.Zero)
        {
            uint owner;
            if (GetWindowThreadProcessId(window, out owner) != 0 && owner == process) matches.Add(window);
        }
        return matches.ToArray();
    }

    public static string Name(IntPtr window)
    {
        var iid = typeof(Accessibility.IAccessible).GUID;
        Accessibility.IAccessible accessible;
        Marshal.ThrowExceptionForHR(AccessibleObjectFromWindow(window, unchecked((uint)-4), ref iid, out accessible));
        try { return accessible.get_accName(0); }
        finally { Marshal.ReleaseComObject(accessible); }
    }

    public static string Content(IntPtr window)
    {
        var text = new StringBuilder(4096);
        ReadText(window, 0xD, (IntPtr)text.Capacity, text);
        return text.ToString();
    }

    public static string Position(IntPtr window)
    {
        Rect bounds;
        if (!GetWindowRect(window, out bounds)) throw new InvalidOperationException();
        return String.Format("{0},{1},{2},{3}", bounds.Left, bounds.Top, bounds.Right - bounds.Left, bounds.Bottom - bounds.Top);
    }

    public static Color NotePixel(IntPtr window, int y)
    {
        Rect bounds;
        var origin = new Point();
        if (!GetWindowRect(window, out bounds) || !ClientToScreen(window, ref origin))
            throw new InvalidOperationException("Cannot locate note client area");
        using (var bitmap = new Bitmap(bounds.Right - bounds.Left, bounds.Bottom - bounds.Top, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
        using (var graphics = Graphics.FromImage(bitmap))
        {
            IntPtr dc = graphics.GetHdc();
            try { if (!PrintWindow(window, dc, 0)) throw new InvalidOperationException("PrintWindow failed"); }
            finally { graphics.ReleaseHdc(dc); }
            return bitmap.GetPixel(origin.X - bounds.Left + 2, origin.Y - bounds.Top + y);
        }
    }

    public static Color Picture(IntPtr window, IntPtr picture, out int pixelWidth)
    {
        Rect bounds, client;
        var origin = new Point();
        if (!GetWindowRect(window, out bounds) || !ClientToScreen(picture, ref origin) || !GetClientRect(picture, out client))
            throw new InvalidOperationException("Cannot locate picture");
        using (var bitmap = new Bitmap(bounds.Right - bounds.Left, bounds.Bottom - bounds.Top, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
        using (var graphics = Graphics.FromImage(bitmap))
        {
            IntPtr dc = graphics.GetHdc();
            try { if (!PrintWindow(window, dc, 0)) throw new InvalidOperationException("PrintWindow failed"); }
            finally { graphics.ReleaseHdc(dc); }
            int x = origin.X - bounds.Left;
            int y = origin.Y - bounds.Top + client.Bottom / 2;
            Color center = bitmap.GetPixel(x + client.Right / 2, y);
            pixelWidth = 0;
            for (int offset = 0; offset < client.Right; offset++)
                if (bitmap.GetPixel(x + offset, y) == center) pixelWidth++;
            return center;
        }
    }
}
'@

$executablePath = (Resolve-Path -LiteralPath $Executable).Path
$tempBase = [IO.Path]::GetTempPath()
$testFolder = Join-Path $tempBase ('DeskKit-note-ui-' + [Guid]::NewGuid().ToString('N'))
$process = $null

function Wait-Notes($class, $count) {
    for ($i = 0; $i -lt 120; $i++) {
        $windows = [NoteSmoke]::Find($process.Id, $class)
        if ($windows.Count -eq $count -and ($class -ne 'DeskKit.Note' -or
            @($windows | Where-Object { [NoteSmoke]::IsWindowVisible($_) -and [NoteSmoke]::GetDlgItem($_, 302) -ne 0 }).Count -eq $count)) {
            return $windows
        }
        if ($process.HasExited) { throw "Native preview exited: $($process.ExitCode)" }
        Start-Sleep -Milliseconds 25
    }
    throw "Expected $count $class windows"
}

function Launch-Preview($data, $source) {
    $arguments = @('--preview-notes', ('"' + $data + '"'))
    if ($source) { $arguments += ('"' + $source + '"') }
    Start-Process -FilePath $executablePath -ArgumentList $arguments -PassThru
}

function Exit-Preview {
    [void][NoteSmoke]::PostMessage($tray, 0x111, [IntPtr]2, [IntPtr]::Zero)
    if (!$process.WaitForExit(3500) -or $process.ExitCode -ne 0) { throw 'Preview quit failed' }
}

function Assert-Picture($note, $picture, $red = 104, $green = 46, $blue = 209, [ref]$measuredWidth) {
    if (![NoteSmoke]::IsWindowVisible($picture)) { throw 'Image control is hidden' }
    Start-Sleep -Milliseconds 150
    $pixelWidth = 0
    $color = [NoteSmoke]::Picture($note, $picture, [ref]$pixelWidth)
    if ($null -ne $measuredWidth) { $measuredWidth.Value = $pixelWidth }
    if ($color.R -ne $red -or $color.G -ne $green -or $color.B -ne $blue) { throw "Incorrect rendered image pixel: $color" }
    "WIC preview pixel=$($color.R),$($color.G),$($color.B)"
}

$dark = (Get-ItemPropertyValue 'HKCU:/Software/Microsoft/Windows/CurrentVersion/Themes/Personalize' 'AppsUseLightTheme' -ErrorAction SilentlyContinue) -eq 0
$paletteNames = @('暖鹅黄', '薄荷绿', '晴空蓝', '樱花粉', '薰衣草紫', $(if ($dark) { '石墨灰' } else { '极简白' }))
$headerColors = if ($dark) { @(0x5C4D1F, 0x1F513E, 0x1E3F6B, 0x66294A, 0x463573, 0x32363E) } else { @(0xFDE68A, 0xA7F3D0, 0xBFDBFE, 0xFBCFE8, 0xDDD6FE, 0xE5E7EB) }
$bodyColors = if ($dark) { @(0x2B2618, 0x182922, 0x182334, 0x2E1B26, 0x231E33, 0x202227) } else { @(0xFFFBEB, 0xECFDF5, 0xEFF6FF, 0xFDF2F8, 0xF5F3FF, 0xFFFFFF) }

function Assert-Palette($note, $index) {
    $button = [NoteSmoke]::GetDlgItem($note, 307)
    if ([NoteSmoke]::Name($button) -cne "切换配色 $($paletteNames[$index])") { throw "Unexpected accessible palette name at index $index" }
    $header = [NoteSmoke]::NotePixel($note, 8).ToArgb() -band 0xFFFFFF
    $body = [NoteSmoke]::NotePixel($note, 44).ToArgb() -band 0xFFFFFF
    if ($header -ne $headerColors[$index] -or $body -ne $bodyColors[$index]) {
        throw ('Palette {0} header 0x{1:X6} body 0x{2:X6}' -f $index, $header, $body)
    }
}

try {
    [void][NoteSmoke]::SetThreadDpiAwarenessContext([IntPtr](-4))
    $data = Join-Path $testFolder 'data'
    $fixture = Join-Path $testFolder 'fixture.png'
    $bmpOriginal = Join-Path $testFolder 'fixture.bmp'
    $dibFixture = Join-Path $testFolder 'fixture.dib'
    [void][IO.Directory]::CreateDirectory($testFolder)
    $bitmap = New-Object Drawing.Bitmap 2048,1024
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.Clear([Drawing.Color]::FromArgb(104,46,209))
        $bitmap.Save($fixture, [Drawing.Imaging.ImageFormat]::Png)
        $bitmap.Save($bmpOriginal, [Drawing.Imaging.ImageFormat]::Bmp)
    } finally { $graphics.Dispose(); $bitmap.Dispose() }
    $bmpStream = [IO.File]::OpenRead($bmpOriginal)
    $dibStream = [IO.File]::Create($dibFixture)
    try {
        $bmpStream.Position = 14
        $bmpStream.CopyTo($dibStream)
    } finally { $dibStream.Dispose(); $bmpStream.Dispose() }

    $process = Launch-Preview $data $fixture
    $tray = Wait-Notes 'DeskKit.Tray' 1
    if (Test-Path -LiteralPath $data) { throw 'Empty startup created the widget database' }
    [void][NoteSmoke]::PostMessage($tray, 0x111, [IntPtr]9, [IntPtr]::Zero)
    $first = Wait-Notes 'DeskKit.Note' 1
    [void][NoteSmoke]::PostMessage($tray, 0x111, [IntPtr]9, [IntPtr]::Zero)
    $second = Wait-Notes 'DeskKit.Note' 2 | Where-Object { $_ -ne $first }
    $editor = [NoteSmoke]::GetDlgItem($first, 302)
    $picture = [NoteSmoke]::GetDlgItem($first, 303)
    if ([NoteSmoke]::Name($editor) -cne '便签正文') { throw ('Incorrect editor accessibility name: ' + [NoteSmoke]::Name($editor)) }
    [void][NoteSmoke]::SetText($editor, 0xC2, [IntPtr]1, "第一张便签`r`nsecond line")
    [void][NoteSmoke]::SetText([NoteSmoke]::GetDlgItem($second, 302), 0xC2, [IntPtr]1, '第二张便签')
    Assert-Palette $first 0
    foreach ($index in 1..5) {
        [void][NoteSmoke]::SendMessage([NoteSmoke]::GetDlgItem($first, 307), 0xF5, [IntPtr]::Zero, [IntPtr]::Zero)
        Assert-Palette $first $index
    }
    [void][NoteSmoke]::SendMessage([NoteSmoke]::GetDlgItem($first, 307), 0xF5, [IntPtr]::Zero, [IntPtr]::Zero)
    Assert-Palette $first 0
    [void][NoteSmoke]::SendMessage([NoteSmoke]::GetDlgItem($first, 307), 0xF5, [IntPtr]::Zero, [IntPtr]::Zero)
    Assert-Palette $first 1
    Assert-Palette $second 0
    [void][NoteSmoke]::SetWindowPos($first, [IntPtr]::Zero, 54, 62, 366, 288, 0x14)
    [void][NoteSmoke]::SendMessage($first, 0x232, [IntPtr]::Zero, [IntPtr]::Zero)
    $firstPosition = [NoteSmoke]::Position($first)
    [void][NoteSmoke]::SetWindowPos($second, [IntPtr]::Zero, 380, 95, 329, 216, 0x14)
    [void][NoteSmoke]::SendMessage($second, 0x232, [IntPtr]::Zero, [IntPtr]::Zero)
    $secondPosition = [NoteSmoke]::Position($second)
    [void][NoteSmoke]::SendMessage($editor, 0x302, [IntPtr]::Zero, [IntPtr]::Zero)
    $saved = @(Get-ChildItem -LiteralPath (Join-Path $data 'images') -Filter '*.png' -File)
    if ($saved.Count -ne 1 -or (Get-FileHash $fixture).Hash -ne (Get-FileHash $saved[0].FullName).Hash) { throw 'Original PNG did not survive the paste path' }
    $originalBytes = [IO.File]::ReadAllBytes($fixture)
    $beforeMove = $afterMove = $afterResize = $afterEnlarge = 0
    Assert-Picture $first $picture -measuredWidth ([ref]$beforeMove)
    if ([NoteSmoke]::Name($picture) -cne '查看图片 1/1') { throw 'Incorrect image accessibility name' }
    [void][NoteSmoke]::SetWindowPos($first, [IntPtr]::Zero, 64, 64, 366, 288, 0x14)
    [void][NoteSmoke]::SendMessage($first, 0x232, [IntPtr]::Zero, [IntPtr]::Zero)
    Assert-Picture $first $picture -measuredWidth ([ref]$afterMove)
    if ($beforeMove -ne $afterMove) { throw 'Moving changed the number of picture pixels' }
    [void][NoteSmoke]::SetWindowPos($first, [IntPtr]::Zero, 54, 62, 410, 318, 0x14)
    [void][NoteSmoke]::SendMessage($first, 0x232, [IntPtr]::Zero, [IntPtr]::Zero)
    Assert-Picture $first $picture -measuredWidth ([ref]$afterResize)
    if ($afterResize -le $afterMove) { throw 'Resizing did not increase the number of picture pixels' }
    $initialDpi = [NoteSmoke]::GetDpiForWindow($first)
    $dpiTransition = $false
    foreach ($screen in [Windows.Forms.Screen]::AllScreens) {
        if ($screen.Bounds.Contains(54, 62)) { continue }
        [void][NoteSmoke]::SetWindowPos($first, [IntPtr]::Zero, ($screen.Bounds.Left + 48), ($screen.Bounds.Top + 48), 410, 318, 0x14)
        $otherDpi = [NoteSmoke]::GetDpiForWindow($first)
        if ($otherDpi -ne $initialDpi) {
            Assert-Picture $first $picture
            $dpiTransition = $true
            "Picture verified after native DPI transition $initialDpi -> $otherDpi"
        }
        [void][NoteSmoke]::SetWindowPos($first, [IntPtr]::Zero, 54, 62, 410, 318, 0x14)
        if ([NoteSmoke]::Position($first) -ne '54,62,410,318') {
            [void][NoteSmoke]::SetWindowPos($first, [IntPtr]::Zero, 54, 62, 410, 318, 0x14)
        }
        [void][NoteSmoke]::SendMessage($first, 0x232, [IntPtr]::Zero, [IntPtr]::Zero)
    }
    if (!$dpiTransition) { "Mixed-DPI transition unavailable at initial DPI $initialDpi" }
    $firstPosition = [NoteSmoke]::Position($first)
    [void][NoteSmoke]::SendMessage($picture, 0xF5, [IntPtr]::Zero, [IntPtr]::Zero)
    Assert-Picture $first $picture -measuredWidth ([ref]$afterEnlarge)
    if ($afterEnlarge -le $afterResize) { throw 'Enlarging did not increase the number of picture pixels' }
    if ([NoteSmoke]::IsWindowVisible($editor) -or [NoteSmoke]::Name($picture) -cne '返回正文') { throw 'Enlarged view did not replace the editor' }
    [void][NoteSmoke]::SendMessage($picture, 0xF5, [IntPtr]::Zero, [IntPtr]::Zero)
    $bitmap = New-Object Drawing.Bitmap 1280,720
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.Clear([Drawing.Color]::FromArgb(17, 183, 92))
        $bitmap.Save($fixture, [Drawing.Imaging.ImageFormat]::Png)
    } finally {
        $graphics.Dispose()
        $bitmap.Dispose()
    }
    [void][NoteSmoke]::SendMessage($editor, 0x302, [IntPtr]::Zero, [IntPtr]::Zero)
    if ([NoteSmoke]::Name($picture) -cne '查看图片 2/2') { throw 'Incorrect second image accessibility name' }
    Assert-Picture $first $picture 17 183 92
    [void][NoteSmoke]::SendMessage($picture, 0xF5, [IntPtr]::Zero, [IntPtr]::Zero)
    [void][NoteSmoke]::SendMessage([NoteSmoke]::GetDlgItem($first, 304), 0xF5, [IntPtr]::Zero, [IntPtr]::Zero)
    Assert-Picture $first $picture
    [IO.File]::Copy($fixture, $saved[0].FullName, $true)
    [void][NoteSmoke]::SendMessage($first, 0x232, [IntPtr]::Zero, [IntPtr]::Zero)
    Assert-Picture $first $picture 17 183 92
    [IO.File]::WriteAllBytes($saved[0].FullName, $originalBytes)
    [void][NoteSmoke]::SendMessage($first, 0x232, [IntPtr]::Zero, [IntPtr]::Zero)
    Assert-Picture $first $picture
    [void][NoteSmoke]::SendMessage([NoteSmoke]::GetDlgItem($first, 305), 0xF5, [IntPtr]::Zero, [IntPtr]::Zero)
    Assert-Picture $first $picture 17 183 92
    [void][NoteSmoke]::SendMessage($first, 0x112, [IntPtr]0x1120, [IntPtr]::Zero)
    if ([NoteSmoke]::IsWindowVisible($picture)) { throw 'Collapsed picture remained visible' }
    [void][NoteSmoke]::SendMessage($first, 0x112, [IntPtr]0x1120, [IntPtr]::Zero)
    Assert-Picture $first $picture 17 183 92
    [void][NoteSmoke]::SendMessage($picture, 0xF5, [IntPtr]::Zero, [IntPtr]::Zero)
    [void][NoteSmoke]::SendMessage($editor, 0xB1, [IntPtr](-1), [IntPtr](-1))
    [void][NoteSmoke]::SetText($editor, 0xC2, [IntPtr]1, '!')
    [void][NoteSmoke]::SendMessage($first, 0x10, [IntPtr]::Zero, [IntPtr]::Zero)
    if ([NoteSmoke]::IsWindow($first)) { throw 'Note window survived close' }
    Exit-Preview

    $process = Launch-Preview $data
    $tray = Wait-Notes 'DeskKit.Tray' 1
    $restored = @{}
    foreach ($note in (Wait-Notes 'DeskKit.Note' 2)) {
        $content = [NoteSmoke]::Content([NoteSmoke]::GetDlgItem($note, 302))
        $restored[$content] = $note
    }
    $first = $restored["第一张便签`r`nsecond line!"]
    $second = $restored['第二张便签']
    if (!$first -or !$second -or [NoteSmoke]::Position($first) -ne $firstPosition -or [NoteSmoke]::Position($second) -ne $secondPosition) {
        $observed = $restored.GetEnumerator() | ForEach-Object { "[$($_.Key)] @ $([NoteSmoke]::Position($_.Value))" }
        throw "Expected both notes at $firstPosition and $secondPosition. Observed: $($observed -join '; ')"
    }
    Assert-Palette $first 1
    Assert-Palette $second 0
    "palette_cycle=6; wrap=True; independent_notes=True; persisted_on_restart=True; dark=$dark"
    Assert-Picture $first ([NoteSmoke]::GetDlgItem($first, 303)) 17 183 92
    Exit-Preview

    $dibData = Join-Path $testFolder 'dib-data'
    $process = Launch-Preview $dibData $dibFixture
    $tray = Wait-Notes 'DeskKit.Tray' 1
    [void][NoteSmoke]::PostMessage($tray, 0x111, [IntPtr]9, [IntPtr]::Zero)
    $note = Wait-Notes 'DeskKit.Note' 1
    [void][NoteSmoke]::SendMessage([NoteSmoke]::GetDlgItem($note, 302), 0x302, [IntPtr]::Zero, [IntPtr]::Zero)
    $saved = @(Get-ChildItem -LiteralPath (Join-Path $dibData 'images') -Filter '*.bmp' -File)
    if ($saved.Count -ne 1 -or (Get-FileHash $bmpOriginal).Hash -ne (Get-FileHash $saved[0].FullName).Hash) { throw 'BMP file wrapping changed the image' }
    Assert-Picture $note ([NoteSmoke]::GetDlgItem($note, 303))
    Exit-Preview
    "Two native notes recovered at $firstPosition and $secondPosition. MSAA names, edit/close, WM_PASTE, PNG and DIB payloads, move, resize, enlarge, rollup, and distinct attachment pixels passed. WinSta0 clipboard untouched."
} finally {
    if ($null -ne $process -and !$process.HasExited) { Stop-Process -Id $process.Id -Force }
    if ((Split-Path -Parent $testFolder) -eq $tempBase.TrimEnd('\') -and (Test-Path -LiteralPath $testFolder)) {
        Remove-Item -LiteralPath $testFolder -Recurse
    }
}
