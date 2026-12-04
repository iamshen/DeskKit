# Windows Sandbox guest only. Map the script and product.zip to C:\fixture (read-only)
# and a fresh empty report folder to C:\results. Disable networking and clipboard redirection.
# Launch Windows PowerShell with -STA -WindowStyle Hidden so its console cannot cover the editor.
$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or
    !(Test-Path -LiteralPath 'C:\fixture\product.zip' -PathType Leaf) -or
    !(Test-Path -LiteralPath 'C:\results' -PathType Container)) {
    throw 'Run this script only in the Windows Sandbox guest.'
}

$report = 'C:\results\result.txt'
function Record([string]$line) { Add-Content -LiteralPath $report -Value $line -Encoding UTF8 }
function Wait-For([scriptblock]$probe, [string]$failure) {
    for ($attempt = 0; $attempt -lt 80; $attempt++) {
        $value = & $probe
        if ($value) { return $value }
        Start-Sleep -Milliseconds 125
    }
    throw $failure
}
function Compare-Pixels([Drawing.Bitmap]$expected, [Drawing.Bitmap]$actual, [string]$stage) {
    if ($expected.Size -ne $actual.Size) { throw "$stage dimensions differ" }
    for ($y = 0; $y -lt $expected.Height; $y++) {
        for ($x = 0; $x -lt $expected.Width; $x++) {
            $before = $expected.GetPixel($x, $y).ToArgb() -band 0xFFFFFF
            $after = $actual.GetPixel($x, $y).ToArgb() -band 0xFFFFFF
            if ($before -ne $after) { throw ('{0} RGB mismatch at {1},{2}: {3:X6} -> {4:X6}' -f $stage,$x,$y,$before,$after) }
        }
    }
}
function Paste-Image {
    [PasteTest]::keybd_event(0x11, 0, 0, [UIntPtr]::Zero)
    [PasteTest]::keybd_event(0x56, 0, 0, [UIntPtr]::Zero)
    [PasteTest]::keybd_event(0x56, 0, 2, [UIntPtr]::Zero)
    [PasteTest]::keybd_event(0x11, 0, 2, [UIntPtr]::Zero)
}

try {
    Add-Type -AssemblyName System.Drawing,System.Windows.Forms,System.IO.Compression.FileSystem
    Add-Type @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class PasteTest {
    public delegate bool Visit(IntPtr hwnd, IntPtr param);
    [DllImport("user32")] public static extern bool EnumWindows(Visit callback, IntPtr arg);
    [DllImport("user32")] public static extern bool EnumChildWindows(IntPtr parent, Visit callback, IntPtr arg);
    [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder name, int count);
    [DllImport("user32")] public static extern IntPtr GetDlgItem(IntPtr hwnd, int id);
    [DllImport("user32")] public static extern IntPtr GetParent(IntPtr hwnd);
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32")] public static extern bool GetGUIThreadInfo(uint thread, ref Gui info);
    [DllImport("user32")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern IntPtr WindowFromPoint(System.Drawing.Point point);
    [DllImport("user32")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32")] public static extern void mouse_event(uint flags, uint x, uint y, uint data, UIntPtr extra);
    [DllImport("user32")] public static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32")] public static extern bool IsClipboardFormatAvailable(uint format);
    [DllImport("user32")] private static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32")] private static extern bool CloseClipboard();
    [DllImport("user32")] private static extern bool EmptyClipboard();
    [DllImport("user32")] private static extern IntPtr GetClipboardData(uint format);
    [DllImport("user32")] private static extern IntPtr SetClipboardData(uint format, IntPtr handle);
    [DllImport("kernel32")] private static extern IntPtr GlobalAlloc(uint flags, UIntPtr size);
    [DllImport("kernel32")] private static extern IntPtr GlobalFree(IntPtr handle);
    [DllImport("kernel32")] private static extern IntPtr GlobalLock(IntPtr handle);
    [DllImport("kernel32")] private static extern bool GlobalUnlock(IntPtr handle);
    [DllImport("kernel32")] private static extern UIntPtr GlobalSize(IntPtr handle);
    [DllImport("user32", CharSet=CharSet.Unicode)] public static extern uint RegisterClipboardFormat(string name);
    [DllImport("user32")] public static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr key, IntPtr parameter);
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct Gui {
        public uint Size, Flags;
        public IntPtr Active, Focus, Capture, Menu, Move, Caret;
        public Rect Cursor;
    }
    public static IntPtr Find(uint expectedPid, string expectedClass) {
        var candidates = new List<IntPtr>();
        Visit scan = delegate(IntPtr hwnd, IntPtr arg) {
            uint pid;
            GetWindowThreadProcessId(hwnd, out pid);
            if (pid == expectedPid) {
                if (ClassName(hwnd) == expectedClass) candidates.Add(hwnd);
            }
            return true;
        };
        EnumWindows(delegate(IntPtr window, IntPtr arg) {
            scan(window, arg);
            EnumChildWindows(window, scan, arg);
            return candidates.Count == 0;
        }, IntPtr.Zero);
        return candidates.Count == 0 ? IntPtr.Zero : candidates[0];
    }
    public static bool IsFocused(IntPtr target) {
        uint pid;
        var info = new Gui { Size = (uint)Marshal.SizeOf(typeof(Gui)) };
        return GetGUIThreadInfo(GetWindowThreadProcessId(target, out pid), ref info) && info.Focus == target;
    }
    public static string ClassName(IntPtr hwnd) {
        var name = new System.Text.StringBuilder(80);
        GetClassName(hwnd, name, name.Capacity);
        return name.ToString();
    }
    public static byte[] GetDib(uint format) {
        if (!OpenClipboard(IntPtr.Zero)) throw new InvalidOperationException("Cannot open guest clipboard");
        try {
            var handle = GetClipboardData(format);
            if (handle == IntPtr.Zero) return null;
            var address = GlobalLock(handle);
            if (address == IntPtr.Zero) throw new InvalidOperationException("Cannot lock guest DIB");
            try {
                var bytes = new byte[checked((int)GlobalSize(handle).ToUInt64())];
                Marshal.Copy(address, bytes, 0, bytes.Length);
                return bytes;
            }
            finally { GlobalUnlock(handle); }
        }
        finally { CloseClipboard(); }
    }
    public static void PutDibs(IntPtr owner, byte[] classic, byte[] v5) {
        if (!OpenClipboard(owner)) throw new InvalidOperationException("Cannot open guest clipboard");
        try {
            if (!EmptyClipboard()) throw new InvalidOperationException("Cannot clear guest clipboard");
            PutDib(8, classic);
            PutDib(17, v5);
        }
        finally { CloseClipboard(); }
    }
    private static void PutDib(uint format, byte[] bytes) {
        var handle = GlobalAlloc(2, (UIntPtr)bytes.Length);
        if (handle == IntPtr.Zero) throw new InvalidOperationException("Cannot allocate guest DIB");
        try {
            var address = GlobalLock(handle);
            if (address == IntPtr.Zero) throw new InvalidOperationException("Cannot lock guest DIB");
            try { Marshal.Copy(bytes, 0, address, bytes.Length); }
            finally { GlobalUnlock(handle); }
            if (SetClipboardData(format, handle) == IntPtr.Zero)
                throw new InvalidOperationException("Cannot place guest DIB");
            handle = IntPtr.Zero;
        }
        finally { if (handle != IntPtr.Zero) GlobalFree(handle); }
    }
}
"@ -ReferencedAssemblies System.Drawing
    [PasteTest]::SetThreadDpiAwarenessContext([IntPtr](-4)) | Out-Null
    $build = Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
    Record ('guest Windows {0} {1}.{2}' -f $build.DisplayVersion, $build.CurrentBuildNumber, $build.UBR)
    [IO.Compression.ZipFile]::ExtractToDirectory('C:\fixture\product.zip', 'C:\DeskKit')
    $exe = 'C:\DeskKit\DeskKit.exe'
    $cli = 'C:\DeskKit\deskkit-cli.exe'
    $data = 'C:\DeskKit\data'
    Record "DeskKit.exe SHA256 $((Get-FileHash -LiteralPath $exe).Hash)"
    New-Item -ItemType Directory $data | Out-Null
    '{"version":2,"displays":[{"device_id":"smoke","resolution":{"width":1920,"height":1080},"fences":[]}]}' |
        Set-Content -Encoding ASCII (Join-Path $data 'layout.json')
    $id = & $cli --note $data add 'Clipboard fixture' 'Body stays unchanged'
    if ($LASTEXITCODE -ne 0) { throw 'Seed failed' }
    $process = Start-Process $exe -PassThru
    $note = Wait-For {
        $handle = [PasteTest]::Find($process.Id, 'DeskKit.Note')
        if ($handle -ne [IntPtr]::Zero) { $handle }
    } 'No restored note in the normal host'
    if (![PasteTest]::PostMessage($note, 0x112, [IntPtr]0x1140, [IntPtr]::Zero)) { throw 'Could not select note topmost mode' }
    Wait-For { [PasteTest]::GetParent($note) -eq [IntPtr]::Zero } 'Note did not enter its independent topmost window mode' | Out-Null
    $editor = [PasteTest]::GetDlgItem($note, 302)

    $sample = New-Object Windows.Forms.Form
    $sample.StartPosition = 'Manual'
    $sample.Location = New-Object Drawing.Point 16,16
    $sample.ClientSize = New-Object Drawing.Size 160,90
    $sample.FormBorderStyle = 'None'
    $sample.BackColor = [Drawing.Color]::RoyalBlue
    $sample.TopMost = $true
    $tile = New-Object Windows.Forms.Panel
    $tile.BackColor = [Drawing.Color]::OrangeRed
    $tile.Dock = 'Left'
    $tile.Width = 80
    $sample.Controls.Add($tile)
    $sample.Show()
    $sample.Refresh()
    [Windows.Forms.Application]::DoEvents()
    Start-Sleep -Milliseconds 350
    $bitmap = New-Object Drawing.Bitmap 160,90,([Drawing.Imaging.PixelFormat]::Format24bppRgb)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $origin = $sample.PointToScreen([Drawing.Point]::Empty)
    try { $graphics.CopyFromScreen($origin, [Drawing.Point]::Empty, $bitmap.Size) }
    finally { $graphics.Dispose(); $sample.Dispose() }
    if (($bitmap.GetPixel(20, 40).ToArgb() -band 0xFFFFFF) -ne ([Drawing.Color]::OrangeRed.ToArgb() -band 0xFFFFFF) -or
        ($bitmap.GetPixel(140, 40).ToArgb() -band 0xFFFFFF) -ne ([Drawing.Color]::RoyalBlue.ToArgb() -band 0xFFFFFF)) {
        throw 'Guest screenshot did not show both probe colors'
    }
    [Windows.Forms.Clipboard]::SetImage($bitmap)
    $png = [PasteTest]::IsClipboardFormatAvailable([PasteTest]::RegisterClipboardFormat('PNG'))
    $dib = [PasteTest]::IsClipboardFormatAvailable(8)
    $dibV5 = [PasteTest]::IsClipboardFormatAvailable(17)
    Record "guest clipboard PNG=$png DIB=$dib DIBV5=$dibV5"
    if (!$png -and !$dib -and !$dibV5) { throw 'Clipboard did not expose a supported image format' }
    $clipboardImage = [Windows.Forms.Clipboard]::GetImage()
    if ($null -eq $clipboardImage) { throw 'No guest clipboard image could be read back' }
    try { Compare-Pixels $bitmap $clipboardImage 'Guest clipboard' }
    finally { $clipboardImage.Dispose() }

    $bounds = New-Object PasteTest+Rect
    if (![PasteTest]::GetWindowRect($editor, [ref]$bounds)) {
        throw 'Could not point to the guest editor'
    }
    $point = New-Object Drawing.Point (($bounds.Left + $bounds.Right) / 2), (($bounds.Top + $bounds.Bottom) / 2)
    $hit = [PasteTest]::WindowFromPoint($point)
    Record "guest editor hit=$([PasteTest]::ClassName($hit)) hwnd=$hit expected=$editor foreground=$([PasteTest]::ClassName([PasteTest]::GetForegroundWindow()))"
    if ($hit -ne $editor -or ![PasteTest]::SetCursorPos($point.X, $point.Y)) { throw 'Guest editor is occluded' }
    [PasteTest]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero)
    [PasteTest]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
    Wait-For { [PasteTest]::IsFocused($editor) } 'Guest click did not focus the note editor' | Out-Null
    Paste-Image

    $stored = Wait-For {
        $notes = & $cli --note $data list | ConvertFrom-Json
        $match = $notes | Where-Object { $_.Id -eq $id -and $_.Images.Count -eq 1 }
        if ($match) { $match }
    } 'Ctrl+V did not persist exactly one attachment on the intended note'
    if ($stored.Markdown -ne 'Body stays unchanged') { throw 'Pasting the image changed the note body' }
    $file = Join-Path $data $stored.Images[0]
    $actual = [Drawing.Bitmap]::FromFile($file)
    try { Compare-Pixels $bitmap $actual 'Note attachment' }
    finally { $actual.Dispose(); $bitmap.Dispose() }
    $encoded = [IO.File]::ReadAllBytes($file)
    Record "screenshot BMP bfOffBits=$([BitConverter]::ToUInt32($encoded, 10)); all 14400 RGB pixels match"
    $capturedDib = [PasteTest]::GetDib(17)

    # The standard V5 begins with three pixels that look like masks and ends with 12 trailing bytes.
    # The accompanying classic DIB confirms the unshifted image data.
    if ($null -eq $capturedDib -or [BitConverter]::ToUInt32($capturedDib, 0) -ne 124) {
        throw 'Could not obtain the guest V5 header to seed the standard regression case'
    }
    $pixelBytes = 32
    $standard = New-Object byte[] (124 + $pixelBytes + 12)
    [Array]::Copy($capturedDib, $standard, 124)
    [BitConverter]::GetBytes([int]4).CopyTo($standard, 4)
    [BitConverter]::GetBytes([int]2).CopyTo($standard, 8)
    [BitConverter]::GetBytes([int]32).CopyTo($standard, 20)
    [Array]::Copy($standard, 40, $standard, 124, 12)
    for ($i = 136; $i -lt $standard.Length; $i++) { $standard[$i] = [byte]$i }
    $classic = New-Object byte[] (52 + $pixelBytes)
    [Array]::Copy($standard, $classic, 52)
    [BitConverter]::GetBytes([int]40).CopyTo($classic, 0)
    [Array]::Copy($standard, 124, $classic, 52, $pixelBytes)
    $owner = New-Object Windows.Forms.Control
    try {
        [PasteTest]::PutDibs($owner.Handle, $classic, $standard)
        if ([Convert]::ToBase64String([PasteTest]::GetDib(17)) -ne [Convert]::ToBase64String($standard)) {
            throw 'Windows changed the standard V5 regression fixture'
        }
        if (![PasteTest]::IsFocused($editor)) { throw 'Note editor lost focus before the standard V5 check' }
        Paste-Image
        $stored = Wait-For {
            $notes = & $cli --note $data list | ConvertFrom-Json
            $match = $notes | Where-Object { $_.Id -eq $id -and $_.Images.Count -eq 2 }
            if ($match) { $match }
        } 'Could not paste the standard V5 regression fixture'
    }
    finally { $owner.Dispose() }
    $encoded = [IO.File]::ReadAllBytes((Join-Path $data $stored.Images[1]))
    if ([BitConverter]::ToUInt32($encoded, 10) -ne 138 -or
        [Convert]::ToBase64String($encoded, 14, $encoded.Length - 14) -ne [Convert]::ToBase64String($standard)) {
        throw 'The standard V5 with mask-like initial pixels and trailing bytes was shifted'
    }
    Record 'standard V5 bfOffBits=138; mask-like initial pixels and trailing bytes preserved'
    $tray = [PasteTest]::Find($process.Id, 'DeskKit.Tray')
    if (![PasteTest]::PostMessage($tray, 0x111, [IntPtr]2, [IntPtr]::Zero) -or
        !$process.WaitForExit(5000) -or $process.ExitCode -ne 0) { throw 'Normal tray exit failed' }
    Record "PASS guest screen 160x90, focused native Ctrl+V, all 14400 RGB pixels match, body and normal exit verified"
}
catch {
    Record "FAIL $($_ | Out-String)"
}
finally {
    shutdown.exe /s /t 0
}
