param([string]$Exe = "$PSScriptRoot/../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe")

$ErrorActionPreference = 'Stop'
$published = (Get-Item -LiteralPath $Exe).FullName

if (-not ('FenceMappingSmoke' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class FenceMappingSmoke
{
    private delegate bool EnumCallback(IntPtr window, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumCallback callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr owner, EnumCallback callback, IntPtr parameter);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int capacity);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder text, int capacity);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageTimeout(IntPtr window,
        uint message, UIntPtr wParam, StringBuilder text, uint options, uint timeout, out UIntPtr result);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32.dll")] private static extern IntPtr GetDlgItem(IntPtr window, int identifier);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetProp(IntPtr window, string name);

    public static bool HasOleDropTarget(IntPtr window)
    {
        return GetProp(window, "OleDropTargetInterface") != IntPtr.Zero;
    }

    public static string Title(IntPtr window)
    {
        var text = new StringBuilder(512);
        GetWindowText(window, text, text.Capacity);
        return text.ToString();
    }

    public static IntPtr Find(uint owner, string className, string title)
    {
        var result = IntPtr.Zero;
        EnumWindows((window, ignored) =>
        {
            uint pid;
            GetWindowThreadProcessId(window, out pid);
            if (pid != owner)
                return true;
            var name = new StringBuilder(128);
            GetClassName(window, name, name.Capacity);
            if (name.ToString() == className && (title == null || Title(window).Contains(title)))
                result = window;
            return result == IntPtr.Zero;
        }, IntPtr.Zero);
        return result;
    }

    public static bool Command(IntPtr window, uint id) { return PostMessage(window, 0x0111, (UIntPtr)id, IntPtr.Zero); }

    public static string DialogText(IntPtr dialog)
    {
        var text = new StringBuilder();
        EnumChildWindows(dialog, (window, ignored) =>
        {
            var name = new StringBuilder(128);
            GetClassName(window, name, name.Capacity);
            if (name.ToString() == "Static")
            {
                var part = new StringBuilder(512);
                UIntPtr unused;
                SendMessageTimeout(window, 0x000D, (UIntPtr)part.Capacity, part, 2, 200, out unused);
                text.AppendLine(part.ToString());
            }
            return true;
        }, IntPtr.Zero);
        return text.ToString().Trim();
    }

    public static bool DialogButton(IntPtr dialog, uint id)
    {
        var button = GetDlgItem(dialog, (int)id);
        if (button == IntPtr.Zero)
        {
            EnumChildWindows(dialog, (child, ignored) =>
            {
                button = GetDlgItem(child, (int)id);
                return button == IntPtr.Zero;
            }, IntPtr.Zero);
        }
        return button != IntPtr.Zero && PostMessage(button, 0x00F5, UIntPtr.Zero, IntPtr.Zero);
    }

    public static bool DoubleClickFirstItem(IntPtr window)
    {
        uint dpi = GetDpiForWindow(window);
        int x = (int)(32 * dpi / 96);
        int y = (int)(60 * dpi / 96);
        return PostMessage(window, 0x0203, (UIntPtr)1, (IntPtr)((y << 16) | x));
    }

    public static bool Back(IntPtr window) { return PostMessage(window, 0x0100, (UIntPtr)8, IntPtr.Zero); }
}
'@
}

function Wait-Until([string]$what, [scriptblock]$condition) {
    $deadline = [DateTime]::UtcNow.AddSeconds(8)
    do {
        if (& $condition) { return }
        if ($null -ne $preview) {
            $errorWindow = Find-Window '#32770' '格子操作失败'
            if ($errorWindow -ne 0) { throw "Preview reported: $([FenceMappingSmoke]::DialogText($errorWindow))" }
            if ($preview.HasExited) { throw "Preview exited $($preview.ExitCode) while waiting for $what." }
        }
        Start-Sleep -Milliseconds 30
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Timed out waiting for $what."
}

function Find-Window([string]$className, [string]$title = '') {
    [FenceMappingSmoke]::Find($preview.Id, $className, $title)
}

function Read-Fences {
    if (Test-Path -LiteralPath $layout) {
        (Get-Content -LiteralPath $layout -Raw | ConvertFrom-Json).displays.fences
    }
}

$temporaryPath = Join-Path ([IO.Path]::GetTempPath()) ('deskkit-fence-mapping-' + [Guid]::NewGuid().ToString('N'))
$temporary = New-Item -Path $temporaryPath -ItemType Directory
$source = $temporary.CreateSubdirectory('a-child')
$profile = $temporary.CreateSubdirectory('z-layout-state')
$layout = Join-Path $profile.FullName 'layout.json'
$marker = Join-Path $source.FullName 'opened.txt'
$fixture = Join-Path $source.FullName 'open.cmd'
$preview = $null

try {
    $preview = Start-Process -FilePath $published -ArgumentList @('--preview-fences', ('"{0}"' -f $profile.FullName)) -PassThru
    Wait-Until 'preview tray' { (Find-Window 'DeskKit.Tray') -ne 0 }
    $tray = Find-Window 'DeskKit.Tray'

    if (![FenceMappingSmoke]::Command($tray, 3)) { throw 'Could not dispatch New fence.' }
    Wait-Until 'ordinary fence' { (Find-Window 'DeskKit.DesktopFence' '新建格子') -ne 0 }
    $ordinary = @(Read-Fences)
    if ($ordinary.Count -ne 1 -or $ordinary[0].tabs[0].is_mapped_folder) { throw 'Expected one saved ordinary fence.' }

    if (![FenceMappingSmoke]::Command($tray, 4)) { throw 'Could not dispatch Map folder.' }
    Wait-Until 'Windows folder picker' { (Find-Window '#32770' '映射文件夹') -ne 0 }
    if (![FenceMappingSmoke]::DialogButton((Find-Window '#32770' '映射文件夹'), 2)) { throw 'Could not cancel the folder picker.' }
    Wait-Until 'cancelled folder picker to close' { (Find-Window '#32770' '映射文件夹') -eq 0 }
    if (@(Read-Fences).Count -ne 1) { throw 'Cancelling the chooser changed the layout.' }

    if (![FenceMappingSmoke]::Command($tray, 4)) { throw 'Could not reopen the folder picker.' }
    Wait-Until 'Windows folder picker to reopen' { (Find-Window '#32770' '映射文件夹') -ne 0 }
    if (![FenceMappingSmoke]::DialogButton((Find-Window '#32770' '映射文件夹'), 1)) { throw 'Could not confirm the temporary folder.' }
    Wait-Until 'mapped preview' { (Find-Window 'DeskKit.DesktopFence' $temporary.Name) -ne 0 }
    $mapped = Find-Window 'DeskKit.DesktopFence' $temporary.Name
    $savedMap = @(Read-Fences | Where-Object { $_.tabs[0].is_mapped_folder })
    if ($savedMap.Count -ne 1 -or $savedMap[0].tabs[0].target_path -ne $temporary.FullName) {
        throw 'The mapped directory was not saved by the native dialog.'
    }
    'ordinary_and_mapped_saved=True; cancelled_picker_preserved_layout=True'

    $ordinaryWindow = Find-Window 'DeskKit.DesktopFence' '新建格子'
    Wait-Until 'native OLE registration on the mapped fence' { [FenceMappingSmoke]::HasOleDropTarget($mapped) }
    if ([FenceMappingSmoke]::HasOleDropTarget($ordinaryWindow)) { throw 'Ordinary fence accepted an OLE target.' }
    [void][FenceMappingSmoke]::Command($tray, 5)
    Wait-Until 'both fences hidden' { ![FenceMappingSmoke]::IsWindowVisible($ordinaryWindow) -and ![FenceMappingSmoke]::IsWindowVisible($mapped) }
    if ([FenceMappingSmoke]::HasOleDropTarget($mapped)) { throw 'Hidden mapped target remained registered.' }
    [void][FenceMappingSmoke]::Command($mapped, 100)
    Wait-Until 'layout rebuilt while hidden' {
        ![FenceMappingSmoke]::IsWindow($mapped) -and
            (Find-Window 'DeskKit.DesktopFence' $temporary.Name) -ne 0 -and
            (Find-Window 'DeskKit.DesktopFence' '新建格子') -ne 0
    }
    $mapped = Find-Window 'DeskKit.DesktopFence' $temporary.Name
    $ordinaryWindow = Find-Window 'DeskKit.DesktopFence' '新建格子'
    if ($mapped -eq 0 -or $ordinaryWindow -eq 0 -or [FenceMappingSmoke]::IsWindowVisible($mapped) -or [FenceMappingSmoke]::IsWindowVisible($ordinaryWindow)) {
        throw 'Layout reload lost hidden state.'
    }
    [void][FenceMappingSmoke]::Command($tray, 5)
    Wait-Until 'both fences restored' { [FenceMappingSmoke]::IsWindowVisible($ordinaryWindow) -and [FenceMappingSmoke]::IsWindowVisible($mapped) }
    Wait-Until 'mapped OLE target restored' { [FenceMappingSmoke]::HasOleDropTarget($mapped) }
    if ([FenceMappingSmoke]::HasOleDropTarget($ordinaryWindow)) { throw 'Ordinary fence accepted a drop target after reload.' }
    'two_fences_hidden=True; reload_preserved_hidden=True; two_fences_restored=True'
    'ole_mapped_only=True; ole_released_when_hidden=True; ole_restored_when_shown=True'

    if (![FenceMappingSmoke]::DoubleClickFirstItem($mapped)) { throw 'Could not double-click the first directory.' }
    Wait-Until 'navigation into the child folder' { [FenceMappingSmoke]::Title($mapped).Contains('a-child') }
    $shell = New-Object -ComObject Shell.Application
    $existingExplorer = @($shell.Windows() | ForEach-Object { $_.HWND })
    [void][FenceMappingSmoke]::Command($mapped, 12)
    Wait-Until 'Explorer showing the mapped root' {
        @($shell.Windows() | Where-Object { $_.Document.Folder.Self.Path -eq $temporary.FullName }).Count -gt 0
    }
    if (![FenceMappingSmoke]::Title($mapped).Contains('a-child')) { throw 'Opening Explorer changed the fence location' }
    foreach ($window in @($shell.Windows())) {
        if ($window.Document.Folder.Self.Path -eq $temporary.FullName -and $window.HWND -notin $existingExplorer) { $window.Quit() }
    }
    'explorer_opened_mapped_root_from_child=True'
    [IO.File]::WriteAllText($fixture, '@echo opened>"%~dp0opened.txt"')
    Start-Sleep -Milliseconds 250
    if (![FenceMappingSmoke]::DoubleClickFirstItem($mapped)) { throw 'Could not double-click the watched file.' }
    Wait-Until 'Windows file association to open a temporary file' { Test-Path -LiteralPath $marker }
    if (![FenceMappingSmoke]::Back($mapped)) { throw 'Could not dispatch Backspace to the mapped fence.' }
    Wait-Until 'return to the mapped root' { ![FenceMappingSmoke]::Title($mapped).Contains('a-child') }
    'entered_directory=True; watched_file_opened=True; returned_to_root=True'

    [void][FenceMappingSmoke]::DoubleClickFirstItem($mapped)
    Wait-Until 'child before retarget' { [FenceMappingSmoke]::Title($mapped).Contains('a-child') }
    foreach ($button in 2, 1) {
        [void][FenceMappingSmoke]::Command($mapped, 11)
        Wait-Until 'retarget picker' { (Find-Window '#32770' '更改映射路径') -ne 0 }
        [void][FenceMappingSmoke]::DialogButton((Find-Window '#32770' '更改映射路径'), $button)
        Wait-Until 'retarget picker closed' { (Find-Window '#32770' '更改映射路径') -eq 0 }
        if ($button -eq 2 -and (@(Read-Fences | Where-Object id -eq $savedMap[0].id)[0].tabs[0].target_path -ne $temporary.FullName)) {throw 'Cancel changed mapping'}
    }
    Wait-Until 'replacement window after saving the mapping' {
        $replacement = Find-Window 'DeskKit.DesktopFence' $temporary.Name
        $replacement -ne 0 -and $replacement -ne $mapped
    }
    Wait-Until 'same fence and tab mapped to child' {
        $after = @(Read-Fences | Where-Object id -eq $savedMap[0].id)[0]
        $after.tabs[0].tab_id -eq $savedMap[0].tabs[0].tab_id -and $after.tabs[0].target_path -eq $source.FullName
    }
    Wait-Until 'new mapped root registered for OLE' { [FenceMappingSmoke]::HasOleDropTarget((Find-Window 'DeskKit.DesktopFence' $temporary.Name)) }
    $mapped = Find-Window 'DeskKit.DesktopFence' $temporary.Name
    'retarget_cancel_confirm_preserve_fence_tab=True'

    if (![FenceMappingSmoke]::Command($mapped, 2)) { throw 'Could not dispatch the Unmap menu command.' }
    Wait-Until 'native Unmap confirmation' { (Find-Window '#32770' '取消映射') -ne 0 }
    if (![FenceMappingSmoke]::DialogButton((Find-Window '#32770' '取消映射'), 6)) { throw 'Could not confirm Unmap.' }
    Wait-Until 'removed map window' { (Find-Window 'DeskKit.DesktopFence' $temporary.Name) -eq 0 }
    $remaining = @(Read-Fences)
    if ($remaining.Count -ne 1 -or $remaining[0].id -ne $ordinary[0].id -or
        !(Test-Path -LiteralPath $fixture) -or !(Test-Path -LiteralPath $marker)) {
        throw 'Unmap changed another fence or removed a source file.'
    }
    'unmap_removed_only_layout=True; source_files_preserved=True'

    if (![FenceMappingSmoke]::Command($tray, 2) -or !$preview.WaitForExit(8000) -or $preview.ExitCode -ne 0) {
        throw 'The preview did not exit through the tray.'
    }
    'preview_exit=0'
} finally {
    if ($null -ne $preview) {
        if (!$preview.HasExited) { $preview.Kill(); $preview.WaitForExit() }
        $preview.Dispose()
    }
    $resolved = Get-Item -LiteralPath $temporary.FullName
    $temp = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar)
    if ($resolved.Parent.FullName -eq $temp -and $resolved.Name -like 'deskkit-fence-mapping-*') {
        $resolved.Delete($true)
    }
}
