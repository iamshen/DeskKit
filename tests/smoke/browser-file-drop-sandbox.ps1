# Windows Sandbox guest only. Map this script and product.zip read-only at C:\fixture
# and a fresh C:\results directory. Disable clipboard redirection and networking.
$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or
    !(Test-Path -LiteralPath 'C:\fixture\product.zip' -PathType Leaf) -or
    !(Test-Path -LiteralPath 'C:\results' -PathType Container)) { throw 'Windows Sandbox guest required.' }
$report = 'C:\results\result.txt'
function Record([string]$line) { Add-Content -LiteralPath $report -Value $line -Encoding UTF8 }
function Wait-For([scriptblock]$probe, [string]$failure, [int]$seconds = 12) {
    $end = (Get-Date).AddSeconds($seconds)
    while ((Get-Date) -lt $end) {
        $value = & $probe
        if ($value) { return $value }
        Start-Sleep -Milliseconds 125
    }
    throw $failure
}

try {
    Add-Type -AssemblyName System.Windows.Forms,System.IO.Compression.FileSystem
    Add-Type @"
using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
public static class DropTest {
    public delegate bool Visit(IntPtr hwnd, IntPtr param);
    [DllImport("user32")] public static extern bool EnumWindows(Visit callback, IntPtr arg);
    [DllImport("user32")] public static extern bool EnumChildWindows(IntPtr parent, Visit callback, IntPtr arg);
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32", CharSet=CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder name, int count);
    [DllImport("user32", CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder name, int count);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32")] public static extern IntPtr GetWindow(IntPtr hwnd, uint command);
    [DllImport("user32")] public static extern IntPtr GetParent(IntPtr hwnd);
    [DllImport("user32")] public static extern IntPtr GetDlgItem(IntPtr hwnd, int id);
    [DllImport("user32")] public static extern IntPtr GetAncestor(IntPtr hwnd, uint flag);
    [DllImport("user32")] public static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32")] public static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32")] public static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32")] public static extern bool ShowWindow(IntPtr hwnd, int command);
    [DllImport("user32")] public static extern bool ShowWindowAsync(IntPtr hwnd, int command);
    [DllImport("user32")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32")] private static extern void mouse_event(uint flags, uint x, uint y, uint data, UIntPtr extra);
    [DllImport("user32")] private static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32")] public static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr key, IntPtr parameter);
    [DllImport("shell32")] private static extern void SHGetSetSettings([In, Out] uint[] settings, uint mask, bool set);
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
    public static IntPtr Find(string windowClass, uint pid, string title, bool children) {
        IntPtr result = IntPtr.Zero;
        Visit scan = delegate(IntPtr hwnd, IntPtr unused) {
            if (ClassName(hwnd) != windowClass || (pid != 0 && Owner(hwnd) != pid) ||
                (!String.IsNullOrEmpty(title) && !Caption(hwnd).StartsWith(title, StringComparison.Ordinal))) return true;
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
    public static bool HideIcons() {
        var settings = new uint[8];
        SHGetSetSettings(settings, 0x4000, false);
        return (settings[0] & (1 << 12)) != 0;
    }
    public static void SetHideIcons(bool hidden) {
        var settings = new uint[8];
        settings[0] = hidden ? 1u << 12 : 0;
        SHGetSetSettings(settings, 0x4000, true);
    }
    public static bool Within(IntPtr window, IntPtr child) {
        for (; child != IntPtr.Zero; child = GetParent(child))
            if (child == window) return true;
        return false;
    }
    public static bool Below(IntPtr window, IntPtr upper) {
        for (IntPtr current = GetWindow(upper, 2); current != IntPtr.Zero; current = GetWindow(current, 2))
            if (current == window) return true;
        return false;
    }
    public static void ShowDesktop() {
        keybd_event(0x5B, 0, 0, UIntPtr.Zero);
        keybd_event(0x44, 0, 0, UIntPtr.Zero);
        keybd_event(0x44, 0, 2, UIntPtr.Zero);
        keybd_event(0x5B, 0, 2, UIntPtr.Zero);
    }
    public static void Drag(Point start, Point end) {
        if (!SetCursorPos(start.X, start.Y)) throw new InvalidOperationException("Guest pointer cannot move");
        Thread.Sleep(100);
        mouse_event(2, 0, 0, 0, UIntPtr.Zero);
        try {
            for (int i = 1; i <= 25; i++) {
                Thread.Sleep(45);
                SetCursorPos(start.X + (end.X - start.X) * i / 25, start.Y + (end.Y - start.Y) * i / 25);
            }
            Thread.Sleep(500);
        }
        finally { mouse_event(4, 0, 0, 0, UIntPtr.Zero); }
    }
}
"@
    [DropTest]::SetThreadDpiAwarenessContext([IntPtr](-4)) | Out-Null
    $build = Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
    Record ('guest Windows {0} {1}.{2}' -f $build.DisplayVersion, $build.CurrentBuildNumber, $build.UBR)
    [IO.Compression.ZipFile]::ExtractToDirectory('C:\fixture\product.zip', 'C:\DeskKit')
    $exe = 'C:\DeskKit\DeskKit.exe'
    Record "DeskKit.exe SHA256 $((Get-FileHash -LiteralPath $exe).Hash)"
    $data = 'C:\DeskKit\data'
    $files = 'C:\probe-files'
    New-Item -ItemType Directory -Path $data,$files | Out-Null
    $file = Join-Path $files ('fixture-' + [char]0x6D4B + [char]0x8BD5 + '.txt')
    [IO.File]::WriteAllBytes($file, [byte[]](0, 1, 2, 32, 65, 128, 255, 13, 10, 66, 67, 0))
    $fileHash = (Get-FileHash -LiteralPath $file).Hash
    $display = [Windows.Forms.Screen]::PrimaryScreen
    $area = $display.WorkingArea
    if ($area.Width -lt 1440 -or $area.Height -lt 850) { throw 'Guest needs space for four independent desktop windows and Edge' }
    $fence = @{id='drop'; title='Browser drop source'; view_mode='list'; rect=@{x=36; y=104; width=254; height=220};
        tabs=@(@{tab_id='root'; target_path=$files; is_mapped_folder=$true})}
    $layout = Join-Path $data 'layout.json'
    @{version=2; theme=@{mode='light'; global_opacity=1}; displays=@(@{device_id=$display.DeviceName;
        resolution=@{width=$display.Bounds.Width; height=$display.Bounds.Height}; fences=@($fence)})} |
        ConvertTo-Json -Depth 8 -Compress | Set-Content -LiteralPath $layout -Encoding ASCII
    $cli = 'C:\DeskKit\deskkit-cli.exe'
    $noteId = & $cli --note $data add 'Hit probe note' 'editable body'
    if ($LASTEXITCODE) { throw 'Could not seed note' }
    & $cli --note $data move $noteId $display.DeviceName 360 110 320 214
    if ($LASTEXITCODE) { throw 'Could not place note' }
    @{widgets=@{todo_window=@{display=$display.DeviceName; x=45; y=370};
        calendar_window=@{display=$display.DeviceName; x=510; y=380}}} |
        ConvertTo-Json -Depth 5 -Compress | Set-Content -LiteralPath (Join-Path $data 'settings.json') -Encoding ASCII
    $explorerPid = (Get-Process explorer | Select-Object -First 1).Id
    $icons = Wait-For {
        $handle = [DropTest]::Find('SysListView32', $explorerPid, '', $true)
        if ($handle -ne [IntPtr]::Zero) { $handle }
    } 'Explorer desktop icon list did not start'
    $iconsBefore = [DropTest]::IsWindowVisible($icons)
    $hiddenBefore = [DropTest]::HideIcons()
    if (!$iconsBefore -or $hiddenBefore) { throw 'Recovery test requires the clean Sandbox default of visible native icons' }
    $process = Start-Process -FilePath $exe -PassThru
    $window = Wait-For {
        $handle = [DropTest]::Find('DeskKit.DesktopFence', $process.Id, '', $true)
        if ($handle -ne [IntPtr]::Zero) { $handle }
        if ($process.HasExited) { throw "DeskKit exited before mounting the fence: $($process.ExitCode)" }
        $errorWindow = [DropTest]::Find('#32770', $process.Id, '', $false)
        if ($errorWindow -ne [IntPtr]::Zero) { throw "DeskKit modal window: $([DropTest]::Caption($errorWindow))" }
    } 'Mapped fence was not mounted by the normal host'
    $rootWindow = [DropTest]::GetAncestor($window, 2)
    $shell = Get-Process -Id ([DropTest]::Owner($rootWindow))
    Record "fence root class=$([DropTest]::ClassName($rootWindow)) owner=$($shell.ProcessName)"
    if ($shell.ProcessName -ne 'explorer') { throw 'Fence is not rooted in the real Explorer guest desktop' }
    $view = [DropTest]::GetParent($icons)
    $tray = Wait-For {
        $handle = [DropTest]::Find('DeskKit.Tray', $process.Id, '', $false)
        if ($handle -ne [IntPtr]::Zero) { $handle }
    } 'Normal tray did not start'
    if (![DropTest]::PostMessage($tray, 0x111, [IntPtr]7, [IntPtr]::Zero) -or
        ![DropTest]::PostMessage($tray, 0x111, [IntPtr]10, [IntPtr]::Zero)) { throw 'Could not open todo and calendar' }
    $bodies = @{}
    foreach ($part in @(@('note','DeskKit.Note','Hit probe note',302),
        @('todo','#32770',([string][char]0x5F85 + [char]0x529E),102),
        @('calendar','#32770',([string][char]0x684C + [char]0x9762 + [char]0x6708 + [char]0x5386),117))) {
        $measured = Wait-For {
            $partHandle = [DropTest]::Find($part[1], $process.Id, $part[2], $true)
            if ($partHandle -eq [IntPtr]::Zero -or ![DropTest]::IsWindowVisible($partHandle) -or
                [DropTest]::GetAncestor($partHandle, 2) -ne $rootWindow) { return }
            $control = [DropTest]::GetDlgItem($partHandle, $part[3])
            $bounds = New-Object DropTest+Rect
            if (![DropTest]::GetWindowRect($control, [ref]$bounds)) { return }
            $point = New-Object DropTest+Point (($bounds.Left + $bounds.Right) / 2), (($bounds.Top + $bounds.Bottom) / 2)
            if ([DropTest]::Within($control, [DropTest]::WindowFromPoint($point))) {
                @{window=$partHandle; control=$control; point=$point}
            }
        } "$($part[0]) control not hit-testable in its Explorer desktop subtree"
        $bodies[$part[0]] = $measured
        Record "desktop $($part[0]) hits $([DropTest]::ClassName($measured.control)) at $($measured.point.X),$($measured.point.Y)"
    }
    $blank = New-Object DropTest+Point ($area.Left + 20), ($area.Top + 315)
    $blankHit = [DropTest]::WindowFromPoint($blank)
    if ([DropTest]::Owner($blankHit) -ne $explorerPid) { throw 'Transparent desktop area blocked Explorer hit testing' }
    Record "transparent desktop point hits $([DropTest]::ClassName($blankHit))"

    @'
<!doctype html>
<meta charset="utf-8">
<title>DeskKit browser probe ready</title>
<style>body{margin:0;display:grid;place-items:center;height:100vh;background:#d7f0fe;color:#193348;font:28px sans-serif}</style>
<main>Drop a DeskKit file here</main>
<script>
document.addEventListener("dragover", event => { event.preventDefault(); event.dataTransfer.dropEffect = "copy"; });
document.addEventListener("dragenter", event => {
  document.title = "DeskKit browser probe dragenter " + event.isTrusted + " " + event.dataTransfer.types.join(",");
});
document.addEventListener("drop", async event => {
  event.preventDefault();
  const file = event.dataTransfer.files[0];
  if (!event.isTrusted || event.dataTransfer.files.length !== 1) {
    document.title = "DeskKit browser probe FAIL count or event";
    return;
  }
  const bytes = new Uint8Array(await file.arrayBuffer());
  const expected = [0, 1, 2, 32, 65, 128, 255, 13, 10, 66, 67, 0];
  const match = file.name === "fixture-\u6D4B\u8BD5.txt" && bytes.length === expected.length &&
    expected.every((value, index) => value === bytes[index]);
  document.title = (match ? "DeskKit browser probe PASS trusted drop " : "DeskKit browser probe FAIL data ") +
    file.name + " " + Array.from(bytes, v => v.toString(16).padStart(2, "0")).join("");
  document.querySelector("main").textContent = document.title;
});
</script>
'@ | Set-Content -LiteralPath 'C:\drop.html' -Encoding ASCII
    $edge = Join-Path ${env:ProgramFiles(x86)} 'Microsoft\Edge\Application\msedge.exe'
    if (!(Test-Path -LiteralPath $edge)) { $edge = Join-Path $env:ProgramFiles 'Microsoft\Edge\Application\msedge.exe' }
    if (!(Test-Path -LiteralPath $edge)) { throw 'Microsoft Edge is unavailable in this Sandbox image.' }
    Record "Edge $((Get-Item -LiteralPath $edge).VersionInfo.FileVersion)"
    Start-Process -FilePath $edge -ArgumentList '--user-data-dir=C:\EdgeProbe --no-first-run --disable-background-networking --new-window file:///C:/drop.html'
    $browser = Wait-For {
        $handle = [DropTest]::Find('Chrome_WidgetWin_1', 0, 'DeskKit browser probe ready', $false)
        if ($handle -ne [IntPtr]::Zero) { $handle }
    } 'Local Edge drop page did not open' 24
    [DropTest]::ShowWindow($browser, 9) | Out-Null
    $edgeWidth = [Math]::Max(500, [int]($area.Width * 0.52))
    $from = New-Object DropTest+Rect
    if (![DropTest]::GetWindowRect($window, [ref]$from)) { throw 'Could not read fence bounds' }
    $scale = [DropTest]::GetDpiForWindow($window) / 96
    $start = New-Object DropTest+Point ($from.Left + 50 * $scale), ($from.Top + 54 * $scale)
    if (![DropTest]::SetWindowPos($browser, [IntPtr]::Zero, ($area.Left + 4), ($area.Top + 4), 740, 440, 0x40)) {
        throw 'Could not overlap foreground Edge with the fence'
    }
    Wait-For { [DropTest]::GetAncestor([DropTest]::WindowFromPoint($start), 2) -eq $browser } 'Foreground Edge should cover the fence' | Out-Null
    [DropTest]::ShowDesktop()
    Wait-For { [DropTest]::WindowFromPoint($start) -eq $window } 'Win+D did not expose the desktop fence' | Out-Null
    foreach ($part in $bodies.Values) {
        if (![DropTest]::Within($part.control, [DropTest]::WindowFromPoint($part.point))) {
            throw 'Win+D did not expose all three desktop widget controls'
        }
    }
    [DropTest]::ShowDesktop()
    Wait-For { [DropTest]::GetAncestor([DropTest]::WindowFromPoint($start), 2) -eq $browser } 'Second Win+D did not restore foreground Edge' | Out-Null
    Record 'foreground Edge covers fence; Win+D reveals all four desktop windows and toggles back'
    if (![DropTest]::SetWindowPos($browser, [IntPtr]::Zero, ($area.Right - $edgeWidth), ($area.Top + 40),
            $edgeWidth, ($area.Height - 105), 0x40)) { throw 'Could not position the browser in the guest' }
    Start-Sleep -Milliseconds 650
    $to = New-Object DropTest+Rect
    if (![DropTest]::GetWindowRect($browser, [ref]$to)) {
        throw 'Could not read native window bounds'
    }
    $end = New-Object DropTest+Point (($to.Left + $to.Right) / 2), (($to.Top + $to.Bottom) / 2)
    $fromHit = [DropTest]::WindowFromPoint($start)
    $toHit = [DropTest]::WindowFromPoint($end)
    Record "guest pointer hit from=$([DropTest]::ClassName($fromHit)) ($($start.X),$($start.Y)) to=$([DropTest]::ClassName($toHit)) ($($end.X),$($end.Y))"
    Record "fence visible=$([DropTest]::IsWindowVisible($window)) icons visible=$([DropTest]::IsWindowVisible($icons)) HideIcons=$([DropTest]::HideIcons()) sibling above=$([DropTest]::ClassName([DropTest]::GetWindow($window, 3)))"
    if ($fromHit -ne $window -or [DropTest]::GetAncestor($toHit, 2) -ne $browser) { throw 'Fence or browser is occluded' }
    $layoutHash = (Get-FileHash -LiteralPath $layout).Hash
    [DropTest]::Drag($start, $end)
    $readBrowser = {
        $caption = [DropTest]::Caption($browser)
        if ($caption -match '^DeskKit browser probe (PASS|FAIL)') { $caption }
    }
    $received = Wait-For $readBrowser 'No native file drop reached the local browser page' 8
    Record $received
    if ($received -notmatch '^DeskKit browser probe PASS') { throw 'The browser received incorrect data' }
    if ((Get-FileHash -LiteralPath $file).Hash -ne $fileHash -or (Get-FileHash -LiteralPath $layout).Hash -ne $layoutHash) {
        throw 'Source file or layout was changed by the browser drop'
    }
    # Change only the isolated guest's native icon visibility, as an external Explorer change.
    [DropTest]::SetHideIcons($false)
    if (![DropTest]::ShowWindowAsync($icons, 8)) { throw 'Could not show guest native icons' }
    Wait-For {
        [DropTest]::IsWindowVisible($icons) -and [DropTest]::Below($window, $view) -and
            @($bodies.Values | Where-Object { ![DropTest]::Below($_.window, $view) }).Count -eq 0
    } 'Visible native icons did not move all four windows behind the DefView' | Out-Null
    Record 'guest native list shown; all four windows return behind DefView'
    [DropTest]::SetHideIcons($true)
    if (![DropTest]::ShowWindowAsync($icons, 0)) { throw 'Could not re-hide guest native icons before testing recovery' }
    Wait-For {
        [DropTest]::HideIcons() -and ![DropTest]::IsWindowVisible($icons) -and [DropTest]::WindowFromPoint($start) -eq $window
    } 'Re-hidden native icons did not restore fence hit testing' | Out-Null
    if (![DropTest]::PostMessage($tray, 0x111, [IntPtr]2, [IntPtr]::Zero) -or
        !$process.WaitForExit(6000) -or $process.ExitCode -ne 0) { throw 'Normal host exit failed' }
    Wait-For {
        [DropTest]::IsWindowVisible($icons) -eq $iconsBefore -and [DropTest]::HideIcons() -eq $hiddenBefore
    } 'Explorer desktop icon state did not return to its baseline' | Out-Null
    Record "PASS source and layout SHA-256 unchanged; Explorer icon visibility=$iconsBefore HideIcons=$hiddenBefore restored; normal exit=0"
    $restarted = Start-Process -FilePath $exe -PassThru
    Wait-For {
        [DropTest]::HideIcons() -and ![DropTest]::IsWindowVisible($icons)
    } 'Restarted host did not take over the native icon list' | Out-Null
    $restarted.Kill()
    if (!$restarted.WaitForExit(5000)) { throw 'Force-killed guest host did not exit' }
    Wait-For {
        [DropTest]::IsWindowVisible($icons) -eq $iconsBefore -and [DropTest]::HideIcons() -eq $hiddenBefore
    } 'Guard did not recover the Explorer icon state after host death' | Out-Null
    Record 'PASS force-kill restores native list visibility and preference'
}
catch { Record "FAIL $($_ | Out-String)" }
finally { shutdown.exe /s /t 0 }
