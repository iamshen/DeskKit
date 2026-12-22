param(
    [string]$DeskKitPath = (Join-Path $PSScriptRoot '../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe')
)

$ErrorActionPreference = 'Stop'
$DeskKitPath = (Resolve-Path -LiteralPath $DeskKitPath).Path
if (-not ('DesktopConflictSmoke' -as [type])) {
    Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;

public static class DesktopConflictSmoke {
    private delegate bool WindowCallback(IntPtr window, IntPtr ignored);

    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowCallback callback, IntPtr ignored);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent, WindowCallback callback, IntPtr ignored);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder text, int size);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SendMessageTimeout(
        IntPtr window, uint message, IntPtr size, StringBuilder text, uint flags, uint timeout, out UIntPtr result);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wparam, IntPtr lparam);

    public static IntPtr FindDialog(uint processId, string title)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows(delegate(IntPtr window, IntPtr ignored) {
            uint pid;
            GetWindowThreadProcessId(window, out pid);
            var text = new StringBuilder(128);
            GetWindowText(window, text, text.Capacity);
            if (pid != processId || text.ToString() != title || !IsWindowVisible(window))
                return true;
            found = window;
            return false;
        }, IntPtr.Zero);
        return found;
    }

    public static IntPtr FindHost(uint processId)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows(delegate(IntPtr parent, IntPtr ignored) {
            var rootClass = ClassName(parent);
            if (rootClass != "Progman" && rootClass != "WorkerW")
                return true;
            EnumChildWindows(parent, delegate(IntPtr child, IntPtr unused) {
                uint pid;
                GetWindowThreadProcessId(child, out pid);
                if (pid != processId || ClassName(child) != "DeskKit.DesktopHost" || !IsWindowVisible(child))
                    return true;
                found = child;
                return false;
            }, IntPtr.Zero);
            return found == IntPtr.Zero;
        }, IntPtr.Zero);
        return found;
    }

    public static string ReadDialogText(IntPtr dialog)
    {
        var message = new StringBuilder();
        EnumChildWindows(dialog, delegate(IntPtr window, IntPtr ignored) {
            if (ClassName(window) == "Static") {
                var text = new StringBuilder(512);
                UIntPtr result;
                SendMessageTimeout(window, 0x000D, (IntPtr)text.Capacity, text, 2, 500, out result);
                message.AppendLine(text.ToString());
            }
            return true;
        }, IntPtr.Zero);
        return message.ToString();
    }

    public static bool CloseWindow(IntPtr dialog)
    {
        return PostMessage(dialog, 0x0010, IntPtr.Zero, IntPtr.Zero);
    }

    public static bool DesktopIconsVisible()
    {
        IntPtr icons = IntPtr.Zero;
        EnumWindows(delegate(IntPtr parent, IntPtr ignored) {
            EnumChildWindows(parent, delegate(IntPtr window, IntPtr unused) {
                if (ClassName(window) == "SHELLDLL_DefView") {
                    EnumChildWindows(window, delegate(IntPtr child, IntPtr extra) {
                        if (ClassName(child) != "SysListView32")
                            return true;
                        icons = child;
                        return false;
                    }, IntPtr.Zero);
                }
                return icons == IntPtr.Zero;
            }, IntPtr.Zero);
            return icons == IntPtr.Zero;
        }, IntPtr.Zero);
        if (icons == IntPtr.Zero)
            throw new InvalidOperationException("Desktop icons ListView was not found in the current session.");
        return IsWindowVisible(icons);
    }

    private static string ClassName(IntPtr window)
    {
        var name = new StringBuilder(128);
        GetClassName(window, name, name.Capacity);
        return name.ToString();
    }
}
"@
}

function Get-DesktopIconState {
    $key = Get-Item 'HKCU:/Software/Microsoft/Windows/CurrentVersion/Explorer/Advanced'
    return '{0}/{1}' -f [DesktopConflictSmoke]::DesktopIconsVisible(), $key.GetValue('HideIcons', '<unset>')
}

function New-Fixture($Name, $Company, $Product, $Architecture = 'anycpu') {
    $source = Join-Path $fixtureDirectory 'ConflictFixture.cs'
    $output = Join-Path $fixtureDirectory "$Name.exe"
    @"
using System.Reflection;
[assembly: AssemblyCompany("$Company")]
[assembly: AssemblyProduct("$Product")]
internal static class ConflictFixture {
    public static void Main() { System.Threading.Thread.Sleep(30000); }
}
"@ | Set-Content -LiteralPath $source -Encoding UTF8
    & $compiler /nologo /target:winexe "/platform:$Architecture" "/out:$output" $source
    if ($LASTEXITCODE -ne 0) { throw "Could not compile fixture $Name." }
    return $output
}

function Test-Startup($Label, [string]$ExpectedProduct) {
    $before = Get-DesktopIconState
    $app = Start-Process -FilePath $DeskKitPath -PassThru
    try {
        $dialog = [IntPtr]::Zero
        $hostWindow = [IntPtr]::Zero
        $deadline = [Diagnostics.Stopwatch]::StartNew()
        while (-not $app.HasExited -and $deadline.ElapsedMilliseconds -lt 5000) {
            $dialog = [DesktopConflictSmoke]::FindDialog($app.Id, 'DeskKit · 桌面工具冲突')
            $hostWindow = [DesktopConflictSmoke]::FindHost($app.Id)
            if ($dialog -ne [IntPtr]::Zero -or $hostWindow -ne [IntPtr]::Zero) { break }
            Start-Sleep -Milliseconds 20
        }

        if ($ExpectedProduct) {
            if ($hostWindow -ne [IntPtr]::Zero -or $dialog -eq [IntPtr]::Zero -or [DesktopConflictSmoke]::ReadDialogText($dialog) -notmatch [regex]::Escape($ExpectedProduct)) {
                throw "$Label did not show the product in a conflict dialog."
            }
            if ((Get-DesktopIconState) -ne $before) { throw "$Label changed the desktop icon state before dismissal." }
            if (-not [DesktopConflictSmoke]::CloseWindow($dialog)) { throw "$Label failed to close the conflict dialog." }
            $expectedExit = 10
        } else {
            if ($dialog -ne [IntPtr]::Zero -or $hostWindow -eq [IntPtr]::Zero) {
                throw "$Label expected a mounted host with no conflict dialog."
            }
            if (-not [DesktopConflictSmoke]::CloseWindow($hostWindow)) { throw "$Label failed to close the desktop host." }
            $expectedExit = 0
        }

        if (-not $app.WaitForExit(5000) -or $app.ExitCode -ne $expectedExit) {
            throw "$Label expected DeskKit exit $expectedExit."
        }
        if ((Get-DesktopIconState) -ne $before) { throw "$Label changed the desktop icon state." }
        Write-Output "$Label exit=$expectedExit host=$hostWindow icon-state=$before"
    } finally {
        if (-not $app.HasExited) { $app.Kill(); $app.WaitForExit() }
        $app.Dispose()
    }
}

function Test-Fixture($Label, $Path, [string]$ExpectedProduct, [string]$Arguments) {
    $launch = @{ FilePath = $Path; WindowStyle = 'Hidden'; PassThru = $true }
    if ($Arguments) { $launch.ArgumentList = $Arguments }
    $fixture = Start-Process @launch
    try {
        if ($fixture.SessionId -ne (Get-Process -Id $PID).SessionId) { throw 'Fixture session does not match the smoke session.' }
        Test-Startup $Label $ExpectedProduct
        if ($fixture.HasExited) { throw "$Label fixture unexpectedly exited." }
    } finally {
        if (-not $fixture.HasExited) { $fixture.Kill(); $fixture.WaitForExit() }
        $fixture.Dispose()
    }
}

$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$fixtureDirectory = Join-Path ([IO.Path]::GetTempPath()) ('DeskKit-ConflictSmoke-' + [guid]::NewGuid().ToString('N'))
New-Item -Path $fixtureDirectory -ItemType Directory | Out-Null
try {
    Copy-Item -LiteralPath $DeskKitPath -Destination (Join-Path $fixtureDirectory 'DeskKit.exe')
    Get-ChildItem -LiteralPath (Split-Path $DeskKitPath) -File |
        Where-Object { $_.Name -eq 'DeskKit.Guard.exe' -or $_.Extension -eq '.dll' } |
        Copy-Item -Destination $fixtureDirectory
    $DeskKitPath = Join-Path $fixtureDirectory 'DeskKit.exe'
    New-Item -ItemType File -Path (Join-Path $fixtureDirectory 'portable.flag') | Out-Null
    Test-Startup 'No candidates'
    $wps = New-Fixture 'wps' 'Kingsoft' 'WPS Office' 'x86'
    Test-Fixture 'WPS ordinary document argument' $wps '' '"report /kdesktop.docx"'
    Test-Fixture 'WPS desktop argument' $wps 'WPS 桌面助手' '"/KDesktop" /StartFrom=desktop_shortcut'
    $wpsService = New-Fixture 'kdesktopservice' 'Zhuhai Kingsoft Office Software Co.,Ltd' 'WPS Office' 'x86'
    Test-Fixture 'WPS desktop service' $wpsService 'WPS 桌面助手'
    $unrelatedService = New-Fixture 'kdesktopservice' 'Other' 'Other Desktop Service' 'x86'
    Test-Fixture 'Unrelated kdesktopservice' $unrelatedService ''
    $tencent = New-Fixture 'DesktopMgr64' 'Tencent' '桌面整理'
    Test-Fixture 'Tencent' $tencent '腾讯桌面整理'
    $unrelated = New-Fixture 'DesktopMgr' 'Other' 'Other Desktop Manager'
    Test-Fixture 'Unrelated DesktopMgr' $unrelated ''
    $coodesker = New-Fixture 'coodesker-x64' 'www.coodesker.com' 'Coodesker'
    Test-Fixture 'Coodesker' $coodesker '酷呆桌面'
    $fences = New-Fixture 'Fences' 'Stardock' 'Fences'
    Test-Fixture 'Stardock Fences' $fences 'Stardock Fences'
} finally {
    if ((Get-Item -LiteralPath $fixtureDirectory).FullName -eq $fixtureDirectory) {
        Remove-Item -LiteralPath $fixtureDirectory -Recurse
    }
}
