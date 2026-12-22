# Guest only. Map old.msi, new.msi and this script read-only to C:\Input, empty output to C:\Output.
$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'Windows Sandbox only' }
function Record([string]$line) { Add-Content C:\Output\result.txt $line -Encoding UTF8 }
function Install-PackageCase($name, $argsText, $expected = 0) {
    $p = Start-Process msiexec.exe "$argsText /L*v C:\Output\$name.log" -PassThru
    if (!$p.WaitForExit(90000)) { throw "Timeout $name" }
    Record "$name exit=$($p.ExitCode)"
    if ($p.ExitCode -ne $expected) { throw "Unexpected $name exit" }
}
function Wait-Condition($check) {
    for ($i = 0; $i -lt 100; ++$i) {
        if (& $check) { return }
        Start-Sleep -Milliseconds 100
    }
    throw "Timeout waiting for $check"
}
function Start-Old {
    Install-PackageCase "baseline$round" '/i C:\old.msi /qn'
    if ($round -eq 1) {
        & $cli --todo $data add default 'upgrade-marker' | Out-Null
        if ($LASTEXITCODE) { throw 'Cannot seed todo' }
    }
    $script:old = Start-Process $exe -PassThru
    Wait-Condition { [Windows]::Tray($old.Id) }
    if (!$old.WaitForInputIdle(10000)) { throw 'Old UI did not initialize' }
    Record "running $($old.Id) $((Get-Item $exe).VersionInfo.FileVersion)"
}
function Invoke-Menu($verb) {
    $request = Start-Process $exe "--desktop-menu-action $verb" -PassThru
    if (!$request.WaitForExit(5000) -or $request.ExitCode -ne 0) { throw "Menu $verb failed" }
}
try {
    Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class Windows {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetDlgItem(IntPtr h,int id);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h,int msg,int w,int l);
    static IntPtr Find(int pid,string cls) {
        int owner;
        IntPtr h = IntPtr.Zero;
        while ((h=FindWindowEx(IntPtr.Zero,h,cls,null))!=IntPtr.Zero) {
            GetWindowThreadProcessId(h,out owner);
            if (owner==pid && (cls=="DeskKit.Tray" || (IsWindowVisible(h) && GetDlgItem(h,112)!=IntPtr.Zero))) return h;
        }
        return IntPtr.Zero;
    }
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
    public static bool Ready(int pid) { return IsWindowEnabled(Find(pid,"DeskKit.Tray")); }
    public static bool Tray(int pid) {return Find(pid,"DeskKit.Tray")!=IntPtr.Zero;}
    public static IntPtr Settings(int pid) {return Find(pid,"#32770");}
}
"@
    Copy-Item C:\Input\*.msi C:\
    $exe = "$env:LOCALAPPDATA\Programs\DeskKit\DeskKit.exe"
    $cli = "$env:LOCALAPPDATA\Programs\DeskKit\deskkit-cli.exe"
    $data = "$env:APPDATA\DeskKit"
    New-Item $data -ItemType Directory -Force | Out-Null
    $settings = "$data\settings.json"
    Set-Content $settings '{"widgets":{"calendar_window":{"topmost":false,"x":123,"y":32}}}' -Encoding ASCII
    $round = 1
    Start-Old
    $hash = (Get-FileHash $settings).Hash
    $oldVersion = (Get-Item $exe).VersionInfo.FileVersionRaw
    Invoke-Menu settings
    Wait-Condition { [Windows]::Settings($old.Id) -ne [IntPtr]::Zero }
    Install-PackageCase busy '/i C:\new.msi /qn' 1603
    if ($old.HasExited -or ![Windows]::Tray($old.Id) -or [Windows]::Settings($old.Id) -eq [IntPtr]::Zero -or
        (Get-Item $exe).VersionInfo.FileVersionRaw -ne $oldVersion) { throw 'Busy instance changed' }
    [void][Windows]::PostMessage([Windows]::Settings($old.Id),16,0,0)
    Wait-Condition { [Windows]::Settings($old.Id) -eq [IntPtr]::Zero -and [Windows]::Ready($old.Id) }
    Record 'busy protected, old settings closed before live test'
    # Default interactive MSI UI. Do not suppress Restart Manager or preclose the running instance.
    Install-PackageCase live '/i C:\new.msi'
    $log = Get-Content C:\Output\live.log -Raw
    if ($log -notmatch "Adding UILevel property. Its value is '5'" -or
        $log -notmatch '(?s)Doing action: StopInstalledDeskKit.*Adding ResumeAfterUpgrade.*Doing action: InstallValidate.*Doing action: InstallFinalize.*Doing action: ResumeDeskKit') {
        throw 'Unexpected interactive MSI sequence'
    }
    if (!$old.HasExited) { throw 'Old process survived upgrade' }
    Wait-Condition { $p = Get-Process DeskKit -ErrorAction SilentlyContinue; $p -and [Windows]::Tray($p.Id) }
    $new = Get-Process DeskKit
    $version = (Get-Item $exe).VersionInfo.FileVersionRaw
    if (@($new).Count -ne 1 -or $new.Path -ne $exe -or $version -le $oldVersion) { throw 'Unexpected new instance' }
    Invoke-Menu settings
    Wait-Condition { [Windows]::Settings($new.Id) -ne [IntPtr]::Zero }
    if ((Get-FileHash $settings).Hash -ne $hash) { throw 'Settings changed' }
    $todos = & $cli --todo $data list default | ConvertFrom-Json
    if ($LASTEXITCODE -or $todos.Content -notcontains 'upgrade-marker') { throw 'Todo missing' }
    Record "new todo=preserved $($new.Id) $version tray settings navigation=112 data=$hash"
    [void][Windows]::PostMessage([Windows]::Settings($new.Id),16,0,0)
    Wait-Condition { [Windows]::Settings($new.Id) -eq [IntPtr]::Zero }
    Invoke-Menu exit
    if (!$new.WaitForExit(10000)) { throw 'Exit timeout' }
    Install-PackageCase remove '/x C:\new.msi /qn'
    $round = 2
    Start-Old
    Invoke-Menu exit
    if (!$old.WaitForExit(10000)) { throw 'Old exit timeout' }
    Install-PackageCase stopped '/i C:\new.msi /qn'
    Start-Sleep -Seconds 2
    if ((Get-Process DeskKit -ErrorAction SilentlyContinue) -or (Get-Item $exe).VersionInfo.FileVersionRaw -ne $version) { throw 'Stopped state lost' }
    Record 'PASS'
} catch {
    Record "FAIL $_ $($_.ScriptStackTrace)"
    exit 1
} finally {
    shutdown.exe /s /t 0 /f
}
