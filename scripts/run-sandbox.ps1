# Run from the host with PowerShell 7. The guest script must shut down its own VM.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Configuration,
    [ValidateRange(5,7200)][int]$TimeoutSeconds = 600,
    [switch]$CheckOnly
)
$ErrorActionPreference = 'Stop'
$path = (Resolve-Path -LiteralPath $Configuration).ProviderPath
if ([IO.Path]::GetExtension($path) -ne '.wsb') { throw 'Expected a .wsb file.' }
[xml]$config = Get-Content -Raw -LiteralPath $path
if ($config.Configuration.Networking -ne 'Disable' -or $config.Configuration.ClipboardRedirection -ne 'Disable') {
    throw 'Disable networking and clipboard redirection in the guest configuration.'
}

function Get-DeskKitSandboxProcesses {
    Get-CimInstance -ClassName Win32_Process -Property Name,ProcessId,ParentProcessId,CreationDate -Filter "Name='WindowsSandbox.exe' OR Name='WindowsSandboxClient.exe'"
}

if (-not ('DeskKitSandboxDialogs' -as [type])) {
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class DeskKitSandboxDialogs {
    delegate bool Visit(IntPtr window, IntPtr data);
    [DllImport("user32")] static extern bool EnumWindows(Visit callback, IntPtr data);
    [DllImport("user32")] static extern bool EnumChildWindows(IntPtr window, Visit callback, IntPtr data);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32")] static extern int GetDlgCtrlID(IntPtr window);
    [DllImport("user32", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr window, StringBuilder text, int count);
    [DllImport("user32", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder text, int count);
    [DllImport("user32")] static extern bool PostMessageW(IntPtr window, uint msg, IntPtr command, IntPtr control);

    static string Read(IntPtr h, bool name=false) {
        var text = new StringBuilder(512);
        if (name) GetClassName(h,text,512); else GetWindowText(h,text,512);
        return text.ToString();
    }
    public static int ActionFor(string message, int id, string label) {
        if (message == "Windows 沙盒正在关闭并将关闭。" && id == 2 && label == "确定") return 2;
        if (message.StartsWith("与沙盒的连接已丢失。", StringComparison.Ordinal)
            && message.Contains("是否要提交有关此问题的反馈") && id == 7 && label == "否(&N)") return 7;
        return 0;
    }
    public static int Handle(uint client) {
        int result = 0;
        EnumWindows((dialog,ignored) => {
            uint pid;
            GetWindowThreadProcessId(dialog,out pid);
            if (pid != client || !IsWindowVisible(dialog) || Read(dialog,true) != "#32770") return true;
            string message = "", label = "";
            IntPtr button = IntPtr.Zero;
            EnumChildWindows(dialog,(child,unused) => {
                if (!IsWindowVisible(child)) return true;
                string kind = Read(child,true);
                if (kind == "Static" && GetDlgCtrlID(child) == 65535) message = Read(child);
                if (kind == "Button" && (GetDlgCtrlID(child)==2 || GetDlgCtrlID(child)==7)) {
                    button = child;
                    label = Read(child);
                }
                return true;
            },IntPtr.Zero);
            if (button == IntPtr.Zero) return true;
            int action = ActionFor(message, GetDlgCtrlID(button), label);
            GetWindowThreadProcessId(dialog,out pid);
            if (action != 0 && pid == client && PostMessageW(dialog,0x111,(IntPtr)action,button))
                result = action;
            return result == 0;
        },IntPtr.Zero);
        return result;
    }
}
"@
}

function Invoke-DeskKitSandboxRun {
    $existing = @(Get-DeskKitSandboxProcesses)
    if ($existing.Count) { throw "Sandbox already present. PIDs $($existing.ProcessId -join ', ')" }
    if ($CheckOnly) { return }
    $started = Get-Date
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $launcher = Start-Process -FilePath "$env:WINDIR\System32\WindowsSandbox.exe" -ArgumentList ('"' + $path + '"') -WindowStyle Hidden -PassThru
    $client = $null
    $lost = $false
    while ($watch.Elapsed.TotalSeconds -lt $TimeoutSeconds) {
        Start-Sleep -Milliseconds 500
        $running = @(Get-DeskKitSandboxProcesses)
        foreach ($item in $running) {
            if ($item.Name -eq 'WindowsSandbox.exe' -and $item.ProcessId -eq $launcher.Id) { continue }
            if ($item.Name -ne 'WindowsSandboxClient.exe' -or $item.ParentProcessId -ne $launcher.Id -or
                $item.CreationDate -lt $started -or ($client -and ($client.ProcessId -ne $item.ProcessId -or
                $client.CreationDate -ne $item.CreationDate))) {
                throw "Unexpected sandbox process $($item.ProcessId). No retry."
            }
            $client = $item
            if ([DeskKitSandboxDialogs]::Handle($item.ProcessId) -eq 7) { $lost = $true }
        }
        if (!$running.Count -and $launcher.HasExited) {
            if ($lost -or !$client -or $launcher.ExitCode -ne 0) { throw 'Sandbox failed or disconnected. Inspect guest results.' }
            return
        }
    }
    throw "Sandbox timed out. Launcher $($launcher.Id), client $($client.ProcessId). Inspect before any further run."
}

$gate = [Threading.Mutex]::new($false,'Global\DeskKit_Sandbox_Run')
$owned = $false
try {
    try { $owned = $gate.WaitOne(0) } catch [Threading.AbandonedMutexException] { $owned = $true }
    if (!$owned) { throw 'Another DeskKit sandbox run holds the lock.' }
    Invoke-DeskKitSandboxRun
} finally {
    if ($owned) { $gate.ReleaseMutex() }
    $gate.Dispose()
}
