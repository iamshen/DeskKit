param([string]$Executable = "$PSScriptRoot/../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe")
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName Accessibility, System.Drawing
Add-Type -ReferencedAssemblies Accessibility, System.Drawing @'
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

public static class TodoWindow
{
    [DllImport("user32", CharSet=CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string type, string title);
    [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("user32")] public static extern IntPtr GetDlgItem(IntPtr window, int id);
    [DllImport("user32")] public static extern bool IsWindow(IntPtr window);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32")] public static extern bool PostMessage(IntPtr window, uint message, IntPtr wp, IntPtr lp);
    [DllImport("user32", CharSet=CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr window, uint message, IntPtr wp, IntPtr lp);
    [DllImport("user32", EntryPoint="SendMessageW", CharSet=CharSet.Unicode)] public static extern IntPtr Text(IntPtr window, uint message, IntPtr wp, string text);
    [DllImport("user32", EntryPoint="SendMessageW", CharSet=CharSet.Unicode)] private static extern IntPtr ReadText(IntPtr window, uint message, IntPtr wp, StringBuilder text);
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

    public static string ComboChoice(IntPtr window, int index)
    {
        var text = new StringBuilder(4096);
        ReadText(window, 0x148, (IntPtr)index, text);
        return text.ToString();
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

function Select-Filter($caption) {
    $combo = [TodoWindow]::GetDlgItem($window, 106)
    $count = [TodoWindow]::SendMessage($combo, 0x146, [IntPtr]::Zero, [IntPtr]::Zero).ToInt32()
    for ($index = 0; $index -lt $count; $index++) {
        if ([TodoWindow]::ComboChoice($combo, $index) -cne $caption) { continue }
        [void][TodoWindow]::SendMessage($combo, 0x14E, [IntPtr]$index, [IntPtr]::Zero)
        [void][TodoWindow]::SendMessage($window, 0x111, [IntPtr](0x10000 + 106), $combo)
        return
    }
    throw "Filter not found: $caption"
}

function New-List($name) {
    [void][TodoWindow]::PostMessage($window, 0x111, [IntPtr]107, [TodoWindow]::GetDlgItem($window, 107))
    $dialog = Find-OwnedWindow '#32770' '新建清单'
    $field = [TodoWindow]::GetDlgItem($dialog, 102)
    Assert-Row $field 0 '清单名称'
    [void][TodoWindow]::Text($field, 0xC, [IntPtr]::Zero, $name)
    [void][TodoWindow]::SendMessage($dialog, 0x111, [IntPtr]1, [IntPtr]::Zero)
}

function Assert-Count($expected) {
    $count = [TodoWindow]::SendMessage($list, 0x18B, [IntPtr]::Zero, [IntPtr]::Zero).ToInt32()
    if ($count -ne $expected) { throw "Expected $expected visible tasks, got $count" }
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
    Start-Sleep -Milliseconds 1100 # Inspect the first redraw after idle release.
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
    $input = [TodoWindow]::GetDlgItem($window, 102)
    Assert-Row ([TodoWindow]::GetDlgItem($window, 106)) 0 '筛选待办'
    New-List '规划'
    Assert-Count 0
    [void][TodoWindow]::Text($input, 0xC, [IntPtr]::Zero, '分类任务')
    [void][TodoWindow]::SendMessage($input, 0x102, [IntPtr]13, [IntPtr]::Zero)
    Assert-Row $list 1 ($pending + '分类任务')
    New-List '空清单'
    Assert-Count 0
    Select-Filter '规划'
    $bodyHit = [IntPtr]((8 -shl 16) -bor 70)
    [void][TodoWindow]::SendMessage($list, 0x201, [IntPtr]1, $bodyHit)
    [void][TodoWindow]::SendMessage($list, 0x202, [IntPtr]::Zero, $bodyHit)
    Assert-Row $list 1 ($pending + '分类任务')
    [void][TodoWindow]::PostMessage($window, 0x111, [IntPtr]108, [TodoWindow]::GetDlgItem($window, 108))
    $dialog = Find-OwnedWindow '#32770' '移到清单'
    Assert-Row ([TodoWindow]::GetDlgItem($dialog, 102)) 0 '目标清单'
    [void][TodoWindow]::SendMessage($dialog, 0x111, [IntPtr]1, [IntPtr]::Zero)
    Assert-Count 0
    Select-Filter '默认清单'
    Assert-Count 3
    Assert-Row $list 2 ($pending + '分类任务')
    Select-Filter '已完成'
    Assert-Count 1
    Assert-Row $list 1 ($completed + 'Same title')
    Select-Filter '今日'
    Assert-Count 0
    Stop-Preview

    @'
import datetime as dt
import sqlite3
import sys
from pathlib import Path
today = dt.date.today()
with sqlite3.connect(Path(sys.argv[1]) / 'deskkit.db') as conn:
    for content, day in [('due today', today), ('due tomorrow', today + dt.timedelta(days=1))]:
        start = dt.datetime.combine(day, dt.time()).timestamp()
        conn.execute("insert into todos(id,list_name,content,due_date,created_at) values (?,?,?,?,unixepoch())",
                     (content, 'Legacy list', content, int(start)))
'@ | python - $tempPath
    if ($LASTEXITCODE -ne 0) { throw 'Could not prepare legacy tasks' }
    $process = Start-Process -FilePath $executablePath -ArgumentList '--preview-todos', ('"' + $tempPath + '"') -PassThru
    $tray = Find-OwnedWindow 'DeskKit.Tray' $null
    $window = Open-Panel
    $list = [TodoWindow]::GetDlgItem($window, 104)
    Assert-Count 5
    Select-Filter '空清单'
    Assert-Count 0
    Select-Filter 'Legacy list'
    Assert-Count 2
    Select-Filter '今日'
    Assert-Count 1
    $todayRow = [TodoWindow]::Name($list, 1)
    if (!$todayRow.StartsWith($pending + 'due today，')) { throw "Unexpected Today row: $todayRow" }
    Select-Filter 'Legacy list'
    [void][TodoWindow]::SendMessage($list, 0x186, [IntPtr]1, [IntPtr]::Zero)
    [void][TodoWindow]::PostMessage($list, 0x100, [IntPtr]0x71, [IntPtr]1)
    $editor = Find-OwnedWindow '#32770' '编辑待办'
    $body = [TodoWindow]::GetDlgItem($editor, 102)
    $priority = [TodoWindow]::GetDlgItem($editor, 201)
    $due = [TodoWindow]::GetDlgItem($editor, 202)
    $reminder = [TodoWindow]::GetDlgItem($editor, 207)
    Assert-Row $body 0 '待办正文'
    Assert-Row $priority 0 '优先级'
    Assert-Row $due 0 '截止时间（年-月-日 时:分，留空不设）'
    Assert-Row $reminder 0 '到期提醒方式'
    $date = [DateTime]::Today.AddDays(-1).AddHours(15).AddMinutes(20).ToString('yyyy-MM-dd HH:mm', [Globalization.CultureInfo]::InvariantCulture)
    [void][TodoWindow]::Text($body, 0xC, [IntPtr]::Zero, '更新优先待办')
    [void][TodoWindow]::Text($due, 0xC, [IntPtr]::Zero, $date)
    [void][TodoWindow]::SendMessage($priority, 0x14E, [IntPtr]2, [IntPtr]::Zero)
    [void][TodoWindow]::SendMessage($reminder, 0x14E, [IntPtr]1, [IntPtr]::Zero)
    [void][TodoWindow]::SendMessage($editor, 0x111, [IntPtr]1, [IntPtr]::Zero)
    $edited = '未完成，高优先级：更新优先待办，逾期 ' + $date
    Assert-Row $list 1 $edited
    Stop-Preview

    $process = Start-Process -FilePath $executablePath -ArgumentList '--preview-todos', ('"' + $tempPath + '"') -PassThru
    $tray = Find-OwnedWindow 'DeskKit.Tray' $null
    $window = Open-Panel
    $list = [TodoWindow]::GetDlgItem($window, 104)
    Select-Filter 'Legacy list'
    Assert-Row $list 1 $edited
    [void][TodoWindow]::SendMessage($list, 0x186, [IntPtr]0, [IntPtr]::Zero)
    [void][TodoWindow]::PostMessage($window, 0x111, [IntPtr]109, [TodoWindow]::GetDlgItem($window, 109))
    $editor = Find-OwnedWindow '#32770' '编辑待办'
    if ([TodoWindow]::SendMessage([TodoWindow]::GetDlgItem($editor, 207), 0x147, [IntPtr]::Zero, [IntPtr]::Zero) -ne [IntPtr]1) { throw 'Reminder mode did not survive restart' }
    [void][TodoWindow]::Text([TodoWindow]::GetDlgItem($editor, 202), 0xC, [IntPtr]::Zero, '')
    [void][TodoWindow]::SendMessage($editor, 0x111, [IntPtr]1, [IntPtr]::Zero)
    Assert-Row $list 1 '未完成，高优先级：更新优先待办'

    $friday = [DateTime]::Today.AddDays(1).AddHours(15).AddMinutes(20)
    while ($friday.DayOfWeek -ne [DayOfWeek]::Friday) { $friday = $friday.AddDays(1) }
    $clockFormat = 'yyyy-MM-dd HH:mm'
    $formatCulture = [Globalization.CultureInfo]::InvariantCulture
    $fridayLabel = $friday.ToString($clockFormat, $formatCulture)
    $mondayLabel = $friday.AddDays(3).ToString($clockFormat, $formatCulture)
    [void][TodoWindow]::PostMessage($list, 0x100, [IntPtr]0x71, [IntPtr]1)
    $editor = Find-OwnedWindow '#32770' '编辑待办'
    $repeat = [TodoWindow]::GetDlgItem($editor, 205)
    Assert-Row $repeat 0 '重复'
    [void][TodoWindow]::Text([TodoWindow]::GetDlgItem($editor, 202), 0xC, [IntPtr]::Zero, $fridayLabel)
    [void][TodoWindow]::SendMessage($repeat, 0x14E, [IntPtr]2, [IntPtr]::Zero)
    [void][TodoWindow]::SendMessage($editor, 0x111, [IntPtr]1, [IntPtr]::Zero)
    Assert-Row $list 1 "未完成，高优先级：更新优先待办，截止 $fridayLabel，工作日重复"
    foreach ($operation in 1..3) {
        [void][TodoWindow]::SendMessage($list, 0x100, [IntPtr]32, [IntPtr]1)
        Assert-Count 3
    }
    Assert-Row $list 1 "未完成，高优先级：更新优先待办，截止 $mondayLabel，工作日重复"
    Assert-Row $list 3 "已完成，高优先级：更新优先待办，截止 $fridayLabel，工作日重复"
    Stop-Preview

    $process = Start-Process -FilePath $executablePath -ArgumentList '--preview-todos', ('"' + $tempPath + '"') -PassThru
    $tray = Find-OwnedWindow 'DeskKit.Tray' $null
    $window = Open-Panel
    $list = [TodoWindow]::GetDlgItem($window, 104)
    Select-Filter 'Legacy list'
    Assert-Count 3
    Assert-Row $list 1 "未完成，高优先级：更新优先待办，截止 $mondayLabel，工作日重复"

    $january = [DateTime]::new([DateTime]::Today.Year + 1, 1, 31, 11, 17, 0)
    $januaryLabel = $january.ToString($clockFormat, $formatCulture)
    $februaryLabel = $january.AddMonths(1).ToString($clockFormat, $formatCulture)
    $marchLabel = $january.AddMonths(2).ToString($clockFormat, $formatCulture)
    [void][TodoWindow]::SendMessage($list, 0x186, [IntPtr]0, [IntPtr]::Zero)
    [void][TodoWindow]::PostMessage($list, 0x100, [IntPtr]0x71, [IntPtr]1)
    $editor = Find-OwnedWindow '#32770' '编辑待办'
    if ([TodoWindow]::SendMessage([TodoWindow]::GetDlgItem($editor, 207), 0x147, [IntPtr]::Zero, [IntPtr]::Zero) -ne [IntPtr]1) { throw 'Successor lost its reminder mode' }
    $repeat = [TodoWindow]::GetDlgItem($editor, 205)
    if ([TodoWindow]::ComboChoice($repeat, 4) -cne '每月') { throw 'Monthly choice missing' }
    [void][TodoWindow]::Text([TodoWindow]::GetDlgItem($editor, 202), 0xC, [IntPtr]::Zero, $januaryLabel)
    [void][TodoWindow]::SendMessage($repeat, 0x14E, [IntPtr]4, [IntPtr]::Zero)
    [void][TodoWindow]::SendMessage($editor, 0x111, [IntPtr]1, [IntPtr]::Zero)
    [void][TodoWindow]::SendMessage($list, 0x100, [IntPtr]32, [IntPtr]1)
    Assert-Row $list 1 "未完成，高优先级：更新优先待办，截止 $februaryLabel，每月重复"
    Stop-Preview

    $process = Start-Process -FilePath $executablePath -ArgumentList '--preview-todos', ('"' + $tempPath + '"') -PassThru
    $tray = Find-OwnedWindow 'DeskKit.Tray' $null
    $window = Open-Panel
    $list = [TodoWindow]::GetDlgItem($window, 104)
    Select-Filter 'Legacy list'
    Assert-Row $list 1 "未完成，高优先级：更新优先待办，截止 $februaryLabel，每月重复"
    [void][TodoWindow]::SendMessage($list, 0x186, [IntPtr]0, [IntPtr]::Zero)
    [void][TodoWindow]::PostMessage($list, 0x100, [IntPtr]0x71, [IntPtr]1)
    $editor = Find-OwnedWindow '#32770' '编辑待办'
    [void][TodoWindow]::Text([TodoWindow]::GetDlgItem($editor, 102), 0xC, [IntPtr]::Zero, '更新月度待办')
    [void][TodoWindow]::SendMessage($editor, 0x111, [IntPtr]1, [IntPtr]::Zero)
    [void][TodoWindow]::SendMessage($list, 0x100, [IntPtr]32, [IntPtr]1)
    Assert-Row $list 1 "未完成，高优先级：更新月度待办，截止 $marchLabel，每月重复"
    Assert-Count 5

    [void][TodoWindow]::PostMessage($tray, 0x111, [IntPtr]12, [IntPtr]::Zero)
    $settings = Find-OwnedWindow '#32770' '设置中心'
    $navigation = [TodoWindow]::GetDlgItem($settings, 112)
    [void][TodoWindow]::SendMessage($navigation, 0x186, [IntPtr]3, [IntPtr]::Zero)
    [void][TodoWindow]::SendMessage($settings, 0x111, [IntPtr]0x10070, $navigation)
    $option = [TodoWindow]::GetDlgItem($settings, 205)
    Assert-Row $option 0 '自动折叠已完成待办'
    if ([TodoWindow]::SendMessage($option, 0xF0, [IntPtr]::Zero, [IntPtr]::Zero) -ne [IntPtr]::Zero) { throw 'Legacy profile must retain sinking' }
    [void][TodoWindow]::SendMessage($option, 0xF1, [IntPtr]1, [IntPtr]::Zero)
    [void][TodoWindow]::SendMessage($settings, 0x111, [IntPtr]1, [IntPtr]::Zero)
    Assert-Count 2
    $fold = [TodoWindow]::GetDlgItem($window, 110)
    Assert-Row $fold 0 '展开已完成（3）'
    [void][TodoWindow]::SendMessage($fold, 0xF5, [IntPtr]::Zero, [IntPtr]::Zero)
    Assert-Count 5
    Assert-Row $fold 0 '收起已完成（3）'
    [void][TodoWindow]::SendMessage($fold, 0xF5, [IntPtr]::Zero, [IntPtr]::Zero)
    Assert-Count 2
    Select-Filter '已完成'
    Assert-Count 4
    if ([TodoWindow]::IsWindowVisible($fold)) { throw 'Completed filter must show the full group' }
    [void][TodoWindow]::SendMessage($list, 0x186, [IntPtr]0, [IntPtr]::Zero)
    [void][TodoWindow]::SendMessage($list, 0x100, [IntPtr]32, [IntPtr]1)
    Assert-Count 3
    Stop-Preview

    $process = Start-Process -FilePath $executablePath -ArgumentList '--preview-todos', ('"' + $tempPath + '"') -PassThru
    $tray = Find-OwnedWindow 'DeskKit.Tray' $null
    $window = Open-Panel
    $list = [TodoWindow]::GetDlgItem($window, 104)
    Assert-Count 5
    Assert-Row ([TodoWindow]::GetDlgItem($window, 110)) 0 '展开已完成（3）'
    Stop-Preview
    'tray, MSAA names, todo settings, automatic fold/expand, completed filter and restore, recurrence and settings after restart passed'
} finally {
    if ($null -ne $process -and !$process.HasExited) { Stop-Process -Id $process.Id -Force }
    if (Test-Path -LiteralPath $tempPath) {
        [System.IO.File]::Delete((Join-Path $tempPath 'deskkit.db'))
        [System.IO.File]::Delete((Join-Path $tempPath 'settings.json'))
        [System.IO.File]::Delete((Join-Path $tempPath 'settings.json.lock'))
        [System.IO.Directory]::Delete($tempPath)
    }
}
