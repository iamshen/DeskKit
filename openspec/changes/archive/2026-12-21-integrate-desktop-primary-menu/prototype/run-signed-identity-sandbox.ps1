param(
    [string]$Fixture = 'C:\fixture',
    [string]$Results = 'C:\results',
    [switch]$KeepGuest,
    [switch]$VerifyUntrustedFallback,
    [switch]$VerifyEnabledUpgrade
)
$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path -LiteralPath $Results -PathType Container)) {
    throw 'Run in the isolated Sandbox account.'
}
$cert = $null
$root = "$env:LOCALAPPDATA\Programs\DeskKit"
$app = Join-Path $root 'DeskKit.exe'
$data = Join-Path $env:APPDATA 'DeskKit'
$menu = 'HKCU:\Software\Classes\DesktopBackground\Shell\DeskKit.DesktopMenu'
$marker = 'HKCU:\Software\DeskKit\DesktopMenuIdentity'
$packageName = 'DeskKit.PrimaryMenu'
function Record([string]$message) {
    $message | Out-File "$Results\identity-lifecycle.txt" -Append -Encoding utf8
}
function Require([bool]$condition, [string]$message) {
    if (!$condition) { throw $message }
    Record "PASS $message"
}
function Wait-Until([scriptblock]$condition, [string]$failure, [int]$seconds = 10) {
    $end = (Get-Date).AddSeconds($seconds)
    do {
        if (& $condition) { return }
        Start-Sleep -Milliseconds 200
    } while ((Get-Date) -lt $end)
    throw $failure
}
function Install-Msi([string]$name, [string]$action, [string]$stage) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    $start = [System.Diagnostics.ProcessStartInfo]::new()
    $start.FileName = Join-Path $env:WINDIR 'System32\msiexec.exe'
    $start.Arguments = '{0} "{1}" /qn /norestart /l*v "{2}"' -f $action, "$Fixture\$name", "$Results\$stage.log"
    $start.CreateNoWindow = $true
    $start.UseShellExecute = $false
    $p = [Diagnostics.Process]::Start($start)
    try {
        if (!$p.WaitForExit(180000)) { throw "MSI $stage timed out" }
        Require ($p.ExitCode -eq 0) "MSI $stage exit $($p.ExitCode) in $($timer.Elapsed.TotalSeconds)s"
    } finally { $p.Dispose() }
}
function Assert-Enabled([version]$version) {
    $registered = @(Get-AppxPackage -Name $packageName)
    Require ($registered.Count -eq 1 -and [version]$registered[0].Version -eq $version) "identity version $version registered"
    $reg = Get-ItemProperty -LiteralPath $menu
    $own = Get-ItemProperty -LiteralPath $marker
    Require ($reg.DeskKitRegistration -eq 1 -and $reg.ModernEnabled -eq 1 -and $own.PackageFullName -eq $registered[0].PackageFullName -and $own.AppPath -ieq $app) 'identity and legacy suppression owned by installed executable'
}
function Assert-Disabled([version]$version) {
    $reg = Get-ItemProperty -LiteralPath $menu
    Record ($reg | Format-List | Out-String)
    Require ($reg.DeskKitRegistration -eq 1 -and $reg.ModernEnabled -eq 0 -and
        $reg.PSObject.Properties.Name -contains 'LegacyDisable') 'modern and legacy commands hidden by owned registration'
    $registered = @(Get-AppxPackage -Name $packageName)
    Require ($registered.Count -eq 1 -and [version]$registered[0].Version -eq $version) "identity $version retained while commands hidden"
}
function Assert-Uninstalled {
    Require (!(Test-Path -LiteralPath $menu)) 'menu registration absent'
    Require (!(Get-AppxPackage -Name $packageName)) 'identity package absent'
    $remaining = Get-ItemProperty -LiteralPath $marker -ErrorAction SilentlyContinue
    Require (!$remaining -or !$remaining.PackageFullName) 'identity ownership marker cleared'
    Require (!(Test-Path -LiteralPath "$root\DeskKit.PrimaryMenu.msix") -and !(Test-Path -LiteralPath "$root\DeskKit.DesktopPrimaryMenu.dll")) 'identity files removed'
}
function Capture([string]$name) {
    $screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bitmap = [Drawing.Bitmap]::new($screen.Width,$screen.Height)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.CopyFromScreen($screen.X,$screen.Y,0,0,$screen.Size)
        $bitmap.Save("$Results\$name.png",[Drawing.Imaging.ImageFormat]::Png)
    } finally { $graphics.Dispose(); $bitmap.Dispose() }
}
function Click([int]$x,[int]$y,[switch]$Right) {
    if (![LifecycleInput]::SetCursorPos($x,$y)) { throw 'Cursor positioning failed' }
    Start-Sleep -Milliseconds 120
    if ($Right) {
        [LifecycleInput]::mouse_event(8,0,0,0,[UIntPtr]::Zero)
        [LifecycleInput]::mouse_event(16,0,0,0,[UIntPtr]::Zero)
    } else {
        [LifecycleInput]::mouse_event(2,0,0,0,[UIntPtr]::Zero)
        [LifecycleInput]::mouse_event(4,0,0,0,[UIntPtr]::Zero)
    }
}
function Start-Host {
    $hostProcess = Start-Process -FilePath $app -PassThru
    Wait-Until { [LifecycleInput]::FindWindow('DeskKit.Tray','桌匣') -ne [IntPtr]::Zero } 'host tray missing' 15
    return $hostProcess
}
function Stop-Host {
    $tray = [LifecycleInput]::FindWindow('DeskKit.Tray','桌匣')
    if ($tray -ne [IntPtr]::Zero) {
        [void][LifecycleInput]::PostMessage($tray,0x111,[IntPtr]2,[IntPtr]::Zero)
        Wait-Until { !(Get-Process DeskKit -ErrorAction SilentlyContinue) } 'host failed normal exit' 15
    }
}
function Toggle-Menu([bool]$enabled) {
    $tray = [LifecycleInput]::FindWindow('DeskKit.Tray','桌匣')
    Require ($tray -ne [IntPtr]::Zero) 'host tray exists'
    $trayPid = [LifecycleInput]::Owner($tray)
    [void][LifecycleInput]::PostMessage($tray,0x111,[IntPtr]12,[IntPtr]::Zero)
    Wait-Until { [LifecycleInput]::FindSettings($trayPid) -ne [IntPtr]::Zero } 'settings controls not ready in tray process' 15
    $settings = [LifecycleInput]::FindSettings($trayPid)
    $checkbox = [LifecycleInput]::GetDlgItem($settings,148)
    $save = [LifecycleInput]::GetDlgItem($settings,1)
    Require ($checkbox -ne [IntPtr]::Zero -and $save -ne [IntPtr]::Zero) 'settings menu and save controls available'
    $initial = [LifecycleInput]::SendMessage($checkbox,0xF0,[IntPtr]::Zero,[IntPtr]::Zero).ToInt32()
    Require ($initial -eq [int](!$enabled)) "settings initial state $initial"
    $checkBounds = New-Object LifecycleInput+RECT
    $saveBounds = New-Object LifecycleInput+RECT
    Require ([LifecycleInput]::GetWindowRect($checkbox,[ref]$checkBounds)) 'checkbox screen bounds'
    Require ([LifecycleInput]::GetWindowRect($save,[ref]$saveBounds)) 'save screen bounds'
    Click ([int](($checkBounds.Left+$checkBounds.Right)/2)) ([int](($checkBounds.Top+$checkBounds.Bottom)/2))
    Wait-Until { [LifecycleInput]::SendMessage($checkbox,0xF0,[IntPtr]::Zero,[IntPtr]::Zero).ToInt32() -eq [int]$enabled } 'settings checkbox not changed'
    Record "Checkbox changed to $([int]$enabled)"
    $saveTimer = [Diagnostics.Stopwatch]::StartNew()
    Click ([int](($saveBounds.Left+$saveBounds.Right)/2)) ([int](($saveBounds.Top+$saveBounds.Bottom)/2))
    Wait-Until { ![LifecycleInput]::IsWindow($settings) } 'settings save did not finish' 10
    Record "Settings closed in $($saveTimer.Elapsed.TotalSeconds)s"
}
try {
    $os = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
    Record "Guest build=$($os.CurrentBuildNumber).$($os.UBR) release=$($os.DisplayVersion)"
    Add-Type -AssemblyName System.Windows.Forms,System.Drawing
    Add-Type @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public static class LifecycleInput {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X,Y; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window,out RECT rect);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(POINT point);
    [DllImport("user32.dll")] private static extern IntPtr GetParent(IntPtr window);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window,IntPtr dc);
    [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr window,IntPtr dc,uint flags);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr dc,int width,int height);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern uint GetPixel(IntPtr dc,int x,int y);
    private static string Color(uint value) {
        return value == 0xffffffff ? "unavailable" : String.Format("#{0:X2}{1:X2}{2:X2}",value & 255,(value >> 8) & 255,(value >> 16) & 255);
    }
    private static bool NearColor(uint screen, uint rgb) {
        if(screen==0xffffffff) return false;
        return Math.Abs((int)(screen & 255)-(int)((rgb >> 16) & 255))<=20 &&
            Math.Abs((int)((screen >> 8) & 255)-(int)((rgb >> 8) & 255))<=20 &&
            Math.Abs((int)((screen >> 16) & 255)-(int)(rgb & 255))<=20;
    }
    private static string CenterEvidence(IntPtr window, RECT rect) {
        int width=rect.Right-rect.Left,height=rect.Bottom-rect.Top;
        if(width<=0 || height<=0) return "emptyRect";
        var center=new POINT { X=rect.Left+width/2,Y=rect.Top+height/2 };
        IntPtr hit=WindowFromPoint(center), ancestor=hit;
        while(ancestor!=IntPtr.Zero && ancestor!=window) ancestor=GetParent(ancestor);
        uint screen=0xffffffff,rendered=0xffffffff;
        IntPtr dc=GetDC(IntPtr.Zero);
        if(dc!=IntPtr.Zero) {
            try {
                screen=GetPixel(dc,center.X,center.Y);
                IntPtr paint=CreateCompatibleDC(dc);
                if(paint!=IntPtr.Zero) {
                    try {
                        IntPtr bitmap=CreateCompatibleBitmap(dc,width,height);
                        if(bitmap!=IntPtr.Zero) {
                            IntPtr original=SelectObject(paint,bitmap);
                            try {
                                if(PrintWindow(window,paint,2)) rendered=GetPixel(paint,width/2,height/2);
                            } finally { SelectObject(paint,original); DeleteObject(bitmap); }
                        }
                    } finally { DeleteDC(paint); }
                }
            } finally { ReleaseDC(IntPtr.Zero,dc); }
        }
        bool bodyPixelMatches=NearColor(screen,0xFFFBEB) || NearColor(screen,0x2B2618);
        return String.Format("center={0},{1} hitHWND={2} hitWithinNote={3} screenRGB={4} PrintWindowRGB={5} warmYellowBodyPixel={6}",
            center.X,center.Y,hit,ancestor==window,Color(screen),Color(rendered),bodyPixelMatches);
    }
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int GetClassName(IntPtr window,StringBuilder text,int size);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr window,StringBuilder text,int size);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window,out uint id);
    private delegate bool EnumWindow(IntPtr window,IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindow callback,IntPtr data);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr parent,EnumWindow callback,IntPtr data);
    public static uint Owner(IntPtr window) {
        uint pid;
        GetWindowThreadProcessId(window,out pid);
        return pid;
    }
    public static IntPtr FindSettings(uint pid) {
        IntPtr result=IntPtr.Zero;
        EnumWindows(delegate(IntPtr window,IntPtr data) {
            if(Owner(window)!=pid || !IsWindowVisible(window)) return true;
            var text=new StringBuilder(64);
            GetClassName(window,text,text.Capacity);
            if(text.ToString()!="#32770") return true;
            GetWindowText(window,text,text.Capacity);
            if(text.ToString()!="设置中心") return true;
            IntPtr check=GetDlgItem(window,148),save=GetDlgItem(window,1);
            if(check==IntPtr.Zero || save==IntPtr.Zero || !IsWindowVisible(check) || !IsWindowVisible(save)) return true;
            result=window;
            return false;
        },IntPtr.Zero);
        return result;
    }
    public static string NoteWindows(uint pid) {
        var result = new StringBuilder();
        EnumWindow scan = delegate(IntPtr window, IntPtr data) {
            uint owner;
            GetWindowThreadProcessId(window,out owner);
            if (owner == pid) {
                var klass = new StringBuilder(64);
                GetClassName(window,klass,klass.Capacity);
                if (klass.ToString() == "DeskKit.Note") {
                    RECT rect;
                    GetWindowRect(window,out rect);
                    result.AppendFormat("HWND={0} visible={1} rect={2},{3},{4},{5} {6}; ",window,IsWindowVisible(window),rect.Left,rect.Top,rect.Right,rect.Bottom,CenterEvidence(window,rect));
                }
            }
            return true;
        };
        EnumWindows(delegate(IntPtr window,IntPtr data) {
            scan(window,data);
            EnumChildWindows(window,scan,data);
            return true;
        },IntPtr.Zero);
        return result.ToString();
    }
    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access,bool inherit,uint id);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] private static extern int GetPackageFullName(IntPtr process,ref uint length,StringBuilder name);
    public static string PackageIdentity(uint id) {
        IntPtr h=OpenProcess(0x1000,false,id);
        if (h==IntPtr.Zero) return "OpenProcess failed";
        try {
            uint length=0;
            int code=GetPackageFullName(h,ref length,null);
            if (code!=122) return "GetPackageFullName="+code;
            var text=new StringBuilder((int)length);
            code=GetPackageFullName(h,ref length,text);
            return code==0 ? text.ToString() : "GetPackageFullName="+code;
        } finally { CloseHandle(h); }
    }
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string klass,string title);
    [DllImport("user32.dll")] public static extern IntPtr GetDlgItem(IntPtr window,int id);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr window,uint message,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr window,uint message,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags,int x,int y,uint data,UIntPtr extra);
}
"@
    $cert = Import-Certificate -FilePath "$Fixture\DeskKit-menu-test.cer" -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople'
    New-Item -ItemType Directory -Path $data -Force | Out-Null
    '{"version":2,"displays":[{"device_id":"fixture","resolution":{"width":1920,"height":1080},"fences":[]}]}' | Set-Content "$data\layout.json" -Encoding UTF8
    Install-Msi 'DeskKit-signed.msi' '/i' 'signed-install'
    Assert-Enabled ([version]'1.0.22.0')
    # These pixels were observed in the clean 1520 x 873 Sandbox work area before this run.
    $screen = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    $desktopProbe = $screen.Width -eq 1520 -and $screen.Height -eq 873
    if ($desktopProbe) {
        Start-Sleep -Seconds 4
        Click 420 205 -Right
        Start-Sleep -Seconds 3
        Capture 'identity-default-menu'
        Click 547 446
        Start-Sleep -Seconds 2
        Capture 'identity-submenu'
        $owners = @(Get-Process explorer,dllhost -ErrorAction SilentlyContinue | Where-Object { $_.Modules | Where-Object ModuleName -eq 'DeskKit.DesktopPrimaryMenu.dll' })
        Record "handler owners: $($owners | ForEach-Object { "$($_.Name):$($_.Id)" })"
        Require (@($owners | Where-Object Name -eq 'dllhost').Count -gt 0 -and @($owners | Where-Object Name -eq 'explorer').Count -eq 0) 'module sampled only in COM surrogate'
        Click 623 480
        Start-Sleep -Seconds 3
        Capture 'identity-note-click'
        Get-CimInstance Win32_Process -Filter "Name='DeskKit.exe'" | ForEach-Object {
            Record "DeskKit PID=$($_.ProcessId) command=$($_.CommandLine) package=$([LifecycleInput]::PackageIdentity($_.ProcessId))"
            $noteEvidence = [LifecycleInput]::NoteWindows($_.ProcessId)
            Record "Note windows: $noteEvidence"
            if ($noteEvidence -match 'visible=True .*hitWithinNote=True') { Record 'PASS native note HWND and center hit-tested' }
            else { Record 'FAIL actual note HWND or center screen hit missing' }
            if ($noteEvidence -match 'warmYellowBodyPixel=True') { Record 'PASS default blank note body pixel visible on the desktop' }
            else { Record 'FAIL default blank note body pixel missing on the desktop' }
        }
        $notes = & "$root\deskkit-cli.exe" --note $data list
        Record "Cold clicked note rows $notes"
        if (@($notes | ConvertFrom-Json).Count -gt 0) { Record 'PASS clicked cold note persisted' }
        else { Record 'FAIL no cold note persisted from screenshot-guided click' }
        Click 230 350
        Click 420 205 -Right
        Start-Sleep -Seconds 3
        Capture 'identity-default-after-note'
        Click 495 487
        Start-Sleep -Seconds 2
        Capture 'identity-classic-menu'
        Click 230 350
    } else { Record "SKIP pixel-guided default click for workarea $($screen.Width)x$($screen.Height)" }
    if (!(Get-Process DeskKit -ErrorAction SilentlyContinue)) { $null = Start-Host }
    Toggle-Menu $false
    Assert-Disabled ([version]'1.0.22.0')
    if ($desktopProbe) {
        Click 420 205 -Right
        Start-Sleep -Seconds 3
        Capture 'identity-disabled-default-menu'
        Click 230 350
    }
    Stop-Host
    Install-Msi 'DeskKit-signed-upgrade.msi' '/i' 'signed-upgrade-disabled'
    Assert-Disabled ([version]'1.0.23.0')
    $null = Start-Host
    Toggle-Menu $true
    Assert-Enabled ([version]'1.0.23.0')
    Stop-Host
    Install-Msi 'DeskKit-signed-upgrade.msi' '/x' 'signed-uninstall'
    Assert-Uninstalled
    Require (!(Test-Path -LiteralPath $app)) 'installed executable removed'
    Record 'PASS signed MSI lifecycle'
    if ($VerifyEnabledUpgrade) {
        Install-Msi 'DeskKit-signed.msi' '/i' 'signed-enabled-reinstall'
        Assert-Enabled ([version]'1.0.22.0')
        Install-Msi 'DeskKit-signed-upgrade.msi' '/i' 'signed-upgrade-enabled'
        Assert-Enabled ([version]'1.0.23.0')
        Install-Msi 'DeskKit-signed-upgrade.msi' '/x' 'signed-enabled-uninstall'
        Assert-Uninstalled
    }
    if ($VerifyUntrustedFallback) {
        Remove-Item -LiteralPath "Cert:\LocalMachine\TrustedPeople\$($cert.Thumbprint)"
        $cert = $null
        Install-Msi 'DeskKit-signed.msi' '/i' 'untrusted-install'
        $fallback = Get-ItemProperty -LiteralPath $menu
        Require ($fallback.DeskKitRegistration -eq 1 -and $fallback.PSObject.Properties.Name -notcontains 'LegacyDisable') 'untrusted MSIX falls back to the classic menu'
        Require (!(Get-AppxPackage -Name $packageName)) 'untrusted MSIX not registered'
        Install-Msi 'DeskKit-signed.msi' '/x' 'untrusted-uninstall'
        Assert-Uninstalled
    }
} catch {
    Record ($_ | Out-String)
    try { Capture 'identity-failure' } catch { Record ($_ | Out-String) }
    throw
} finally {
    try { if (Get-Command Stop-Host -ErrorAction SilentlyContinue) { Stop-Host } } catch { Record ($_ | Out-String) }
    if ($cert) { Remove-Item -LiteralPath "Cert:\LocalMachine\TrustedPeople\$($cert.Thumbprint)" -ErrorAction SilentlyContinue }
    if (!$KeepGuest) { shutdown.exe /s /t 0 }
}
