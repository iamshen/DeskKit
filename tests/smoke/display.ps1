param([string]$Exe = "$PSScriptRoot/../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe")
$ErrorActionPreference='Stop'
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class DisplayCheck {
 [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p,IntPtr a,string name,string title);
 [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32")] static extern IntPtr GetParent(IntPtr h);
 [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32")] static extern IntPtr GetWindow(IntPtr h,uint cmd);
 [DllImport("user32")] static extern uint GetDpiForWindow(IntPtr h);
 [StructLayout(LayoutKind.Sequential)] struct Rect { public int left,top,right,bottom; }
 [DllImport("user32")] static extern bool GetClientRect(IntPtr h,out Rect rect);
 [DllImport("user32")] public static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
 [DllImport("user32")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpiContext);
 [DllImport("user32")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int width,int height,uint flags);
 public static void DisturbLayout(IntPtr h,uint pid,bool broadcast){
  if(!SetWindowPos(h,IntPtr.Zero,3,5,321,211,0x4010))throw new InvalidOperationException("无法改变测试宿主位置");
  if(broadcast){
   var observer=FindWindowEx(IntPtr.Zero,IntPtr.Zero,"DeskKit.DesktopHost","DeskKit.Display");
   uint owner;
   if(observer==IntPtr.Zero || GetWindowThreadProcessId(observer,out owner)==0 || owner!=pid ||
      !PostMessage(observer,0x7e,IntPtr.Zero,IntPtr.Zero))throw new InvalidOperationException("未能通知显示变化");
  }
 }
 public static IntPtr Find(uint pid) {
  foreach(string cls in new[]{"WorkerW","Progman"}){
   IntPtr p=IntPtr.Zero;
   while((p=FindWindowEx(IntPtr.Zero,p,cls,null))!=IntPtr.Zero){
    var h=FindWindowEx(p,IntPtr.Zero,"DeskKit.DesktopHost","DeskKit");
    uint owner; if(h!=IntPtr.Zero && GetWindowThreadProcessId(h,out owner)!=0 && owner==pid)return h;
   }
  }
  return IntPtr.Zero;
 }
 delegate bool MonitorProc(IntPtr monitor,IntPtr dc,IntPtr rect,IntPtr data);
 [DllImport("user32")] static extern bool EnumDisplayMonitors(IntPtr hdc,IntPtr rect,MonitorProc proc,IntPtr data);
 [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr CreateWindowEx(uint ex,string cls,string title,uint style,int x,int y,int width,int height,IntPtr parent,IntPtr menu,IntPtr module,IntPtr arg);
 [DllImport("user32")] static extern bool DestroyWindow(IntPtr h);
 [DllImport("user32")] static extern IntPtr MonitorFromWindow(IntPtr h,uint flags);
 [DllImport("user32")] static extern bool GetWindowRect(IntPtr h,out Rect rect);
 [StructLayout(LayoutKind.Sequential)] struct Point {public int x,y;}
 [DllImport("user32")] static extern bool ClientToScreen(IntPtr h,ref Point p);
 public static uint[] MonitorDpis() {
  var old=SetThreadDpiAwarenessContext(new IntPtr(-4));
  if(old==IntPtr.Zero)throw new InvalidOperationException("无法设置 PMv2 测量上下文");
  try {
   var dpis=new System.Collections.Generic.List<uint>();
   bool ok=EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,delegate(IntPtr monitor,IntPtr dc,IntPtr rect,IntPtr data){
    var bounds=(Rect)Marshal.PtrToStructure(rect,typeof(Rect));
    var probe=CreateWindowEx(0x80,"STATIC",null,0x80000000,bounds.left+1,bounds.top+1,1,1,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
    if(probe==IntPtr.Zero)return false;
    try {
     uint dpi=GetDpiForWindow(probe);
     if(dpi==0 || MonitorFromWindow(probe,0)!=monitor)return false;
     dpis.Add(dpi);return true;
    }finally{DestroyWindow(probe);}
   },IntPtr.Zero);
   if(!ok || dpis.Count==0)throw new InvalidOperationException("无法读取活动显示器 DPI");
   return dpis.ToArray();
  }finally{SetThreadDpiAwarenessContext(old);}
 }
 public static string Inspect(IntPtr h){
  var old=SetThreadDpiAwarenessContext(new IntPtr(-4));
  try {
   var p=GetParent(h);var icons=FindWindowEx(p,IntPtr.Zero,"SHELLDLL_DefView",null);
   var prev=GetWindow(h,3);while(prev!=IntPtr.Zero && prev!=icons)prev=GetWindow(prev,3);
   var wallpaper=FindWindowEx(p,IntPtr.Zero,"WorkerW",null);
   if(wallpaper!=IntPtr.Zero) {
    var below=GetWindow(h,2);while(below!=IntPtr.Zero && below!=wallpaper)below=GetWindow(below,2);
    if(below!=wallpaper)throw new InvalidOperationException("壁纸层高于宿主");
   }
   var origin=new Point();Rect window;
   if(!ClientToScreen(p,ref origin)||!GetWindowRect(h,out window)||origin.x!=window.left||origin.y!=window.top)
    throw new InvalidOperationException("宿主与父客户区原点不一致");
   Rect desktop,host;GetClientRect(p,out desktop);GetClientRect(h,out host);
   if(p==IntPtr.Zero || icons==IntPtr.Zero || prev!=icons || !IsWindowVisible(h) ||
      !GetClientRect(p,out desktop) || !GetClientRect(h,out host) ||
      desktop.right<=0 || desktop.bottom<=0 || desktop.right!=host.right || desktop.bottom!=host.bottom)throw new InvalidOperationException("parent="+p+" previous="+prev+" icons="+icons+" visible="+IsWindowVisible(h)+" parentPixels="+desktop.right+"x"+desktop.bottom+" hostPixels="+host.right+"x"+host.bottom);
   return "hwnd="+h+" parent="+p+" pixels="+host.right+"x"+host.bottom+" dpi="+GetDpiForWindow(h);
  }finally{SetThreadDpiAwarenessContext(old);}
 }
}
"@
$proc=Start-Process (Resolve-Path $Exe) -PassThru -WindowStyle Hidden
try {
    $limit=[DateTime]::UtcNow.AddSeconds(5)
    do {
        $hwnd=[DisplayCheck]::Find($proc.Id)
        if ($hwnd -ne [IntPtr]::Zero) { break }
        if ($proc.HasExited) { throw "宿主退出 $($proc.ExitCode)" }
        Start-Sleep -Milliseconds 50
    } while ([DateTime]::UtcNow -lt $limit)
    [DisplayCheck]::Inspect($hwnd)
    "monitorDpis=$([DisplayCheck]::MonitorDpis() -join ',')"
    $shell=New-Object -ComObject Shell.Application
    try {
        foreach ($round in 1..2) {
            $shell.ToggleDesktop()
            Start-Sleep -Milliseconds 400
            try {
                "显示桌面 $round $([DisplayCheck]::Inspect($hwnd))"
            }
            finally { $shell.ToggleDesktop(); Start-Sleep -Milliseconds 400 }
            "返回桌面 $round $([DisplayCheck]::Inspect($hwnd))"
        }
    } finally { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($shell) }
    foreach ($notify in $true,$false) {
        [DisplayCheck]::DisturbLayout($hwnd,$proc.Id,$notify)
        Start-Sleep -Milliseconds 50
        $end = [DateTime]::UtcNow.AddSeconds(2)
        do {
            try { $result = [DisplayCheck]::Inspect($hwnd); break }
            catch { if ([DateTime]::UtcNow -ge $end) { throw }; Start-Sleep -Milliseconds 30 }
        } while ($true)
        "layoutRecovered=True displayNotification=$notify $result"
    }
    if (![DisplayCheck]::PostMessage($hwnd,16,0,0) -or !$proc.WaitForExit(3000) -or $proc.ExitCode -ne 0) { throw '宿主未正常关闭' }
} finally {
    if (!$proc.HasExited) {$proc.Kill(); $proc.WaitForExit()}
    $proc.Dispose()
}
