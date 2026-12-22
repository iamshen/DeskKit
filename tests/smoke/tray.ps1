param([string]$Exe = "$PSScriptRoot/../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe", [switch]$OpenOverflowInSandbox)
$ErrorActionPreference = 'Stop'
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class TrayCheck {
 [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p,IntPtr a,string c,string title);
 [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint owner);
 [DllImport("user32")] public static extern bool PostMessage(IntPtr h,uint message,UIntPtr w,IntPtr l);
 [StructLayout(LayoutKind.Sequential)] struct Identifier {public uint size; public IntPtr window; public uint id; public Guid guid;}
 [StructLayout(LayoutKind.Sequential)] struct Rect {public int l,t,r,b;}
 [DllImport("shell32")] static extern int Shell_NotifyIconGetRect(ref Identifier id,out Rect rect);
 public static bool Registered(IntPtr h){var id=new Identifier{size=(uint)Marshal.SizeOf(typeof(Identifier)),window=h,id=1};Rect rect;return Shell_NotifyIconGetRect(ref id,out rect)>=0;}
 public static IntPtr Find(uint pid) {
  IntPtr window=IntPtr.Zero;
  while((window=FindWindowEx(IntPtr.Zero,window,"DeskKit.Tray",null))!=IntPtr.Zero){uint owner;GetWindowThreadProcessId(window,out owner);if(owner==pid)return window;}
  return IntPtr.Zero;
 }
}
"@
function Show-SandboxOverflow {
    if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'Sandbox only' }
    Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
    $root = [Windows.Automation.AutomationElement]::RootElement
    $bar = $root.FindFirst([Windows.Automation.TreeScope]::Children,
        [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ClassNameProperty,'Shell_TrayWnd'))
    foreach ($name in '显示隐藏的图标','Show hidden icons') {
        $button = $bar.FindFirst([Windows.Automation.TreeScope]::Descendants,
            [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,$name))
        if ($button) {
            $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
            return
        }
    }
}
function Wait-Tray($process, [IntPtr]$previous) {
    $opened = $false
    $end = [DateTime]::UtcNow.AddSeconds(5)
    do {
        $window = [TrayCheck]::Find($process.Id)
        if ($window -ne [IntPtr]::Zero -and $window -ne $previous -and [TrayCheck]::Registered($window)) { return $window }
        if ($process.HasExited) { throw "宿主退出 $($process.ExitCode)" }
        if ($OpenOverflowInSandbox -and !$opened -and $window -ne [IntPtr]::Zero -and $window -ne $previous) {
            $opened = $true
            Show-SandboxOverflow
        }
        Start-Sleep -Milliseconds 50
    } while ([DateTime]::UtcNow -lt $end)
    throw '未在系统通知区找到 DeskKit'
}
$proc = Start-Process (Resolve-Path $Exe) -PassThru -WindowStyle Hidden
try {
    $first = Wait-Tray $proc ([IntPtr]::Zero)
    if (![TrayCheck]::PostMessage($first,0x111,[UIntPtr]::new([uint32]1),0)) { throw '重启派发失败' }
    $next = Wait-Tray $proc $first
    if ([TrayCheck]::Registered($first)) { throw '旧图标仍存在' }
    if (![TrayCheck]::PostMessage($next,0x111,[UIntPtr]::new([uint32]2),0) -or !$proc.WaitForExit(3000) -or $proc.ExitCode -ne 0) { throw '退出失败' }
    if ([TrayCheck]::Registered($next)) { throw '托盘图标残留' }
    "pid=$($proc.Id) firstTray=$first restartedTray=$next exit=$($proc.ExitCode) iconsRemoved=True"
} finally {
    if (!$proc.HasExited) { $proc.Kill(); $proc.WaitForExit() }
    $proc.Dispose()
}
