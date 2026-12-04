param([string]$Exe = "$PSScriptRoot/../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe")
$ErrorActionPreference='Stop'
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class MeasureReady {
 [DllImport("user32",CharSet=CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent,IntPtr previous,string name,string title);
 [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32")] public static extern bool PostMessage(IntPtr h,uint msg,UIntPtr wp,IntPtr lp);
 [DllImport("user32",EntryPoint="GetWindowLongW")] private static extern int GetStyle(IntPtr h,int index);
 public static bool IconsHidden(){
  foreach(var kind in new[]{"Progman","WorkerW"}){
   IntPtr p=IntPtr.Zero;
   while((p=FindWindowEx(IntPtr.Zero,p,kind,null))!=IntPtr.Zero){
    IntPtr view=FindWindowEx(p,IntPtr.Zero,"SHELLDLL_DefView",null);
    if(view==IntPtr.Zero)continue;
    var list=FindWindowEx(view,IntPtr.Zero,"SysListView32",null);
    if(list!=IntPtr.Zero)return (GetStyle(list,-16)&0x10000000)==0;
   }
  }
  throw new InvalidOperationException("未找到图标视图");
 }
 public static IntPtr Tray(uint pid){
  IntPtr h=IntPtr.Zero;
  while((h=FindWindowEx(IntPtr.Zero,h,"DeskKit.Tray",null))!=IntPtr.Zero){uint owner;GetWindowThreadProcessId(h,out owner);if(owner==pid)return h;}
  return IntPtr.Zero;
 }
}
"@
$info=[Diagnostics.ProcessStartInfo]::new((Resolve-Path -LiteralPath $Exe).Path)
$info.UseShellExecute=$false
$info.WindowStyle='Hidden'
$originalHidden=[MeasureReady]::IconsHidden()
$watch=[Diagnostics.Stopwatch]::StartNew()
$hostProc=[Diagnostics.Process]::Start($info)
try {
    do {
        $hwnd=[MeasureReady]::Tray($hostProc.Id)
        if ($hostProc.HasExited -or $watch.ElapsedMilliseconds -gt 5000) {throw '托盘就绪超时'}
        $ready=($hwnd -ne [IntPtr]::Zero -and [MeasureReady]::IconsHidden())
        if (!$ready) {[Threading.Thread]::Sleep(2)}
    } while (!$ready)
    $watch.Stop()
    Start-Sleep -Seconds 5
    $children=@(Get-CimInstance Win32_Process -Filter "ParentProcessId=$($hostProc.Id) AND (Name='DeskKit.exe' OR Name='DeskKit.Guard.exe')" | Where-Object { $_.CommandLine -like '*--watch-icon-recovery*' })
    $ids=@($hostProc.Id)+@($children | ForEach-Object {[int]$_.ProcessId})
    if (!$originalHidden -and $children.Count -ne 1) {throw "预期一个恢复进程，实际为 $($children.Count)"}
    $procs=Get-Process -Id $ids
    $ws=($procs | Measure-Object WorkingSet64 -Sum).Sum
    $private=($procs | Measure-Object PrivateMemorySize64 -Sum).Sum
    $privateWs=(Get-CimInstance Win32_PerfFormattedData_PerfProc_Process | Where-Object {$_.IDProcess -in $ids} | Measure-Object WorkingSetPrivate -Sum).Sum
    "launchToTrayAndIconTakeoverMs=$($watch.ElapsedMilliseconds) idleSeconds=5 processes=$($ids -join ',') workingSetBytes=$ws privateWorkingSetBytes=$privateWs privateBytes=$private"
    if (![MeasureReady]::PostMessage($hwnd,0x111,[UIntPtr]2,0) -or !$hostProc.WaitForExit(5000) -or $hostProc.ExitCode -ne 0) {throw '退出失败'}
    if ([MeasureReady]::IconsHidden() -ne $originalHidden) {throw '退出后桌面状态有变'}
} finally {
    if (!$hostProc.HasExited){$hostProc.Kill();$hostProc.WaitForExit()}
    $hostProc.Dispose()
}
