param(
    [string]$Fixture = 'C:\fixture',
    [string]$Results = 'C:\results',
    [string]$InstalledDirectory = "$env:LOCALAPPDATA\Programs\DeskKit",
    [switch]$KeepGuest
)
$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path -LiteralPath $Results -PathType Container)) {
    throw 'Run this script as the isolated Windows Sandbox account.'
}
$identity = 'DeskKit.PrimaryMenuProbe'
$certificate = $null
$copy = Join-Path $env:TEMP 'DeskKitPrimaryMenuProbe'
$ok = $false
function Record([string]$message) {
    $message | Out-File -LiteralPath (Join-Path $Results 'primary-menu-probe.txt') -Append -Encoding utf8
}
try {
    New-Item -ItemType Directory -Force $copy | Out-Null
    Copy-Item "$Fixture\DeskKit.DesktopPrimaryMenu.dll", "$Fixture\DeskKit.PrimaryMenuProbe.msix", "$Fixture\signtool.exe" $copy
    Copy-Item "$Fixture\Assets" $copy -Recurse
    if (Test-Path -LiteralPath "$Fixture\DeskKit-x64.msi") {
        $install = Start-Process msiexec.exe -ArgumentList ('/i "{0}" /qn /norestart /l*v "{1}"' -f "$Fixture\DeskKit-x64.msi", "$Results\primary-menu-msi.log") -Wait -PassThru -WindowStyle Hidden
        if ($install.ExitCode -ne 0) { throw "MSI install returned $($install.ExitCode)" }
    }
    if (!(Test-Path -LiteralPath "$InstalledDirectory\DeskKit.exe")) { throw 'DeskKit install is missing' }
    Copy-Item -LiteralPath "$copy\DeskKit.DesktopPrimaryMenu.dll", "$copy\Assets" -Destination $InstalledDirectory -Recurse
    $certificate = New-SelfSignedCertificate -Type Custom -Subject 'CN=DeskKit Primary Menu Sandbox Probe' -KeyUsage DigitalSignature -CertStoreLocation 'Cert:\CurrentUser\My' -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3')
    Export-Certificate -Cert $certificate -FilePath "$copy\sandbox.cer" | Out-Null
    Import-Certificate -FilePath "$copy\sandbox.cer" -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople' | Out-Null
    & "$copy\signtool.exe" sign /fd SHA256 /sha1 $certificate.Thumbprint "$copy\DeskKit.PrimaryMenuProbe.msix" | Out-File -LiteralPath "$Results\sign.txt"
    if ($LASTEXITCODE -ne 0) { throw "SignTool exited $LASTEXITCODE" }
    Add-AppxPackage -Path "$copy\DeskKit.PrimaryMenuProbe.msix" -ExternalLocation $InstalledDirectory
    Get-AppxPackage -Name $identity | Select-Object Name, PackageFullName, InstallLocation, Status | Format-List | Out-String | Out-File "$Results\package.txt"
    Record "Registered package on Windows $([System.Environment]::OSVersion.Version)"
    Start-Sleep -Seconds 2
    # Attach to the guest's real desktop and inspect the default context menu using
    # the Windows UI Automation tree. No menu forcing or registry policy changes.
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, WindowsBase, System.Windows.Forms, System.Drawing
    Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class GuestInput {
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int x, int y, uint data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
}
"@
    $zero = [UIntPtr]::Zero
    function ClickAt([int]$x,[int]$y,[switch]$Right) {
        if (![GuestInput]::SetCursorPos($x,$y)) { throw 'Cursor positioning failed' }
        Start-Sleep -Milliseconds 100
        if ($Right) {
            [GuestInput]::mouse_event(8,0,0,0,$zero)
            [GuestInput]::mouse_event(16,0,0,0,$zero)
        } else {
            [GuestInput]::mouse_event(2,0,0,0,$zero)
            [GuestInput]::mouse_event(4,0,0,0,$zero)
        }
    }
    function Capture([string]$name) {
        $screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
        $bitmap = [System.Drawing.Bitmap]::new($screen.Width,$screen.Height)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        try {
            $graphics.CopyFromScreen($screen.X,$screen.Y,0,0,$screen.Size)
            $bitmap.Save((Join-Path $Results "$name.png"),[System.Drawing.Imaging.ImageFormat]::Png)
        } finally {
            $graphics.Dispose()
            $bitmap.Dispose()
        }
    }
    $root = [Windows.Automation.AutomationElement]::RootElement
    function MenuItem([string]$label) {
        $condition = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty, $label)
        $matches = $root.FindAll([Windows.Automation.TreeScope]::Descendants, $condition)
        foreach ($entry in $matches) {
            try {
                $current = $entry.Current
                if (!$current.IsOffscreen -and $current.BoundingRectangle.Width -gt 0 -and $current.BoundingRectangle.Height -gt 0) { return $entry }
            } catch [Windows.Automation.ElementNotAvailableException] {}
        }
        return $null
    }
    function ScanMenu([string]$label) {
        # XAML popup fragments sometimes expose their labels only through hit testing.
        $walker = [Windows.Automation.TreeWalker]::RawViewWalker
        $work = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
        $anchorX = [int]($work.Left+$work.Width*.53)
        $anchorY = [int]($work.Top+$work.Height*.55)
        $seen = [System.Collections.Generic.HashSet[string]]::new()
        foreach ($x in @(($anchorX+58),($anchorX+110),($anchorX+190),($anchorX+275),($anchorX-70),($anchorX-160))) {
            for ($y=$anchorY-60; $y -lt [Math]::Min($work.Bottom,$anchorY+350); $y+=12) {
                try {
                    $entry = [Windows.Automation.AutomationElement]::FromPoint([Windows.Point]::new($x,$y))
                    for ($level=0; $entry -and $level -lt 4; $level++) {
                        $name=$entry.Current.Name
                        $rect=$entry.Current.BoundingRectangle
                        if ($name -and $seen.Add($name)) { Record "Hit $x,$y : $name [$($entry.Current.ControlType.ProgrammaticName)]" }
                        if ($name -eq $label -and $rect.Width -gt 0 -and $rect.Height -gt 0 -and $rect.Contains([Windows.Point]::new($x,$y))) {
                            Record "Found $label at $x,$y with $($entry.Current.ControlType.ProgrammaticName)"
                            return $entry
                        }
                        $entry = $walker.GetParent($entry)
                    }
                } catch [Windows.Automation.ElementNotAvailableException] {}
            }
        }
        return $null
    }
    function AwaitMenu([string]$label) {
        $until = (Get-Date).AddSeconds(6)
        do {
            $entry = MenuItem $label
            if ($entry) { return $entry }
            Start-Sleep -Milliseconds 200
        } while ((Get-Date) -lt $until)
        return ScanMenu $label
    }
    function ClickItem($entry) {
        $rect = $entry.Current.BoundingRectangle
        ClickAt ([int]($rect.Left+$rect.Width/2)) ([int]($rect.Top+$rect.Height/2))
    }
    function CloseMenu {
        $work = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
        ClickAt ([int]($work.Left+$work.Width*.15)) ([int]($work.Top+$work.Height*.40))
    }
    function RightClickDesktop {
        $work = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
        ClickAt ([int]($work.Left+$work.Width*.53)) ([int]($work.Top+$work.Height*.55)) -Right
        Start-Sleep -Milliseconds 250
    }
    RightClickDesktop
    Capture 'primary-menu'
    $entry = AwaitMenu '桌匣'
    if (!$entry) { throw 'DeskKit was not visible in default context menu' }
    Record 'Default desktop context menu has 桌匣'
    ClickItem $entry
    Start-Sleep -Milliseconds 400
    Capture 'primary-submenu'
    $child = AwaitMenu '新建桌面便签'
    if (!$child) { throw 'DeskKit subcommands unavailable' }
    Record 'Default desktop context menu exposes the note command'
    $owners = @()
    foreach ($p in @(Get-Process explorer,dllhost -ErrorAction SilentlyContinue)) {
        try {
            if ($p.Modules | Where-Object ModuleName -eq 'DeskKit.DesktopPrimaryMenu.dll') {
                $owners += "$($p.ProcessName) $($p.Id)"
            }
        } catch { Record "Module scan denied for $($p.ProcessName) $($p.Id)" }
    }
    Record "Handler module owners: $($owners -join ', ')"
    if (!($owners -match '^dllhost ') -or ($owners -match '^explorer ')) { throw 'Expected handler to live only in the system surrogate' }
    ClickItem $child
    Start-Sleep -Seconds 3
    Capture 'primary-command'
    if (Test-Path "$env:TEMP\DeskKitPrimaryMenuInvoke.txt") { Record (Get-Content "$env:TEMP\DeskKitPrimaryMenuInvoke.txt" -Raw) }
    Get-CimInstance Win32_Process -Filter "Name='DeskKit.exe'" | ForEach-Object { Record "DeskKit PID=$($_.ProcessId) command=$($_.CommandLine)" }
    if (!(Get-Process DeskKit -ErrorAction SilentlyContinue)) { throw 'Command did not start DeskKit' }
    Record 'Note command started installed DeskKit process'
    CloseMenu
    $ok = $true
} catch {
    Record ($_ | Out-String)
} finally {
    try {
        if (Get-Command CloseMenu -ErrorAction SilentlyContinue) {
            CloseMenu
            CloseMenu
            Start-Sleep -Milliseconds 500
        }
        Record 'Package removal started'
        $removeTimer = [Diagnostics.Stopwatch]::StartNew()
        $start = [System.Diagnostics.ProcessStartInfo]::new()
        $start.FileName = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
        $start.Arguments = '-NoProfile -NonInteractive -Command "Get-AppxPackage -Name DeskKit.PrimaryMenuProbe | Remove-AppxPackage -ErrorAction Stop"'
        $start.CreateNoWindow = $true
        $start.UseShellExecute = $false
        $removal = [Diagnostics.Process]::Start($start)
        try {
            if (!$removal.WaitForExit(120000)) { throw 'Probe package removal timed out after 120 seconds' }
            if ($removal.ExitCode -ne 0) { throw "Probe package removal exited $($removal.ExitCode)" }
        } finally { $removal.Dispose() }
        if (Get-AppxPackage -Name $identity) { throw 'Probe package still registered' }
        Record "Package removal verified in $($removeTimer.Elapsed.TotalSeconds) seconds"
    } catch { Record ($_ | Out-String); $ok = $false }
    if ($certificate) {
        Remove-Item -LiteralPath "Cert:\LocalMachine\TrustedPeople\$($certificate.Thumbprint)" -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath "Cert:\CurrentUser\My\$($certificate.Thumbprint)" -ErrorAction SilentlyContinue
    }
    if ($ok) { Record 'PASS prototype registration, default menu, submenu, surrogate, command launch and package removal' }
    if (!$KeepGuest) { shutdown.exe /s /t 0 }
}
