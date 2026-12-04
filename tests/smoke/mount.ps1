param([string]$Exe = "$PSScriptRoot/../../src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe")
$ErrorActionPreference = 'Stop'
Add-Type @"
using System;
using System.Runtime.InteropServices;
using System.Text;
public static class MountCheck {
 [DllImport("user32", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr p,IntPtr a,string c,string t);
 [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
 [DllImport("user32")] public static extern IntPtr GetParent(IntPtr h);
 [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32")] public static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);
 [DllImport("user32")] public static extern IntPtr GetWindow(IntPtr h,uint cmd);
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
 struct StartupInfo {
  public int size; public string reserved,desktop,title;
  public uint x,y,xSize,ySize,xChars,yChars,fill,flags;
  public short show,reservedSize;
  public IntPtr reservedPtr,input,output,error;
 }
 [StructLayout(LayoutKind.Sequential)] struct ProcessInfo {public IntPtr process,thread;public uint pid,tid;}
 [DllImport("user32",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr CreateDesktop(string name,IntPtr device,IntPtr mode,uint flags,uint access,IntPtr security);
 [DllImport("user32")] static extern bool CloseDesktop(IntPtr desktop);
 [DllImport("kernel32",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateProcess(string exe,string args,IntPtr psa,IntPtr tsa,bool inherit,uint flags,IntPtr env,string cwd,ref StartupInfo si,out ProcessInfo pi);
 [DllImport("kernel32")] static extern uint WaitForSingleObject(IntPtr h,uint ms);
 [DllImport("kernel32")] static extern bool GetExitCodeProcess(IntPtr h,out uint code);
 [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
 [DllImport("kernel32")] static extern bool TerminateProcess(IntPtr h,uint code);
 public static uint EmptyDesktopExit(string exe) {
  string name="DeskKitSmoke"+Guid.NewGuid().ToString("N");
  IntPtr desk=CreateDesktop(name,IntPtr.Zero,IntPtr.Zero,0,0x1ff,IntPtr.Zero);
  if(desk==IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
  try {
   var si=new StartupInfo {size=Marshal.SizeOf(typeof(StartupInfo)),desktop=name};
   ProcessInfo pi;
   if(!CreateProcess(exe,null,IntPtr.Zero,IntPtr.Zero,false,0,IntPtr.Zero,null,ref si,out pi))throw new System.ComponentModel.Win32Exception();
   try {
    if(WaitForSingleObject(pi.process,5000)!=0){TerminateProcess(pi.process,1);throw new TimeoutException();}
    uint code;if(!GetExitCodeProcess(pi.process,out code))throw new System.ComponentModel.Win32Exception();
    return code;
   } finally {CloseHandle(pi.thread);CloseHandle(pi.process);}
  } finally {CloseDesktop(desk);}
 }
 public static IntPtr Find(uint pid,out string kind) {
  foreach(string cls in new[]{"Progman","WorkerW"}){
   IntPtr parent=IntPtr.Zero;
   while((parent=FindWindowEx(IntPtr.Zero,parent,cls,null))!=IntPtr.Zero){
    IntPtr child=IntPtr.Zero;
    while((child=FindWindowEx(parent,child,"DeskKit.DesktopHost",null))!=IntPtr.Zero){
     uint owner; GetWindowThreadProcessId(child,out owner);
     if(owner==pid && GetParent(child)==parent){kind=cls;return child;}
    }
   }
  }
  kind=null;return IntPtr.Zero;
 }
}
"@
$proc = Start-Process -FilePath (Resolve-Path $Exe) -WindowStyle Hidden -PassThru
try {
    $deadline = [DateTime]::UtcNow.AddSeconds(5)
    do {
        $kind = ''
        $hwnd = [MountCheck]::Find($proc.Id, [ref]$kind)
        if ($hwnd -ne [IntPtr]::Zero -and [MountCheck]::IsWindowVisible($hwnd)) { break }
        if ($proc.HasExited) { throw "宿主退出 $($proc.ExitCode)" }
        Start-Sleep -Milliseconds 30
    } while ([DateTime]::UtcNow -lt $deadline)
    if ($hwnd -eq [IntPtr]::Zero) { throw '宿主未挂载' }
    $parent = [MountCheck]::GetParent($hwnd)
    $icons = [MountCheck]::FindWindowEx($parent,0,'SHELLDLL_DefView',$null)
    if ($icons -eq [IntPtr]::Zero -or ![MountCheck]::IsWindowVisible($hwnd)) { throw '图标视图或宿主不可见' }
    $above = [MountCheck]::GetWindow($hwnd,3)
    while ($above -ne [IntPtr]::Zero -and $above -ne $icons) { $above = [MountCheck]::GetWindow($above,3) }
    if ($above -ne $icons) { throw '图标层级错误' }
    if (![MountCheck]::PostMessage($hwnd,16,0,0)) { throw '关闭消息无法送达宿主' }
    if (!$proc.WaitForExit(5000)) { throw "宿主退出超时，窗口标题 $($proc.MainWindowTitle)" }
    if ($proc.ExitCode -ne 0) { throw "宿主退出码 $($proc.ExitCode)" }
    "parentClass=$kind parent=$parent hwnd=$hwnd icons=$icons exit=$($proc.ExitCode)"
} finally {
    if (!$proc.HasExited) { $proc.Kill(); $proc.WaitForExit() }
    $proc.Dispose()
}
$emptyExit = [MountCheck]::EmptyDesktopExit((Resolve-Path $Exe).Path)
if ($emptyExit -ne 3) { throw "空桌面意外退出码 $emptyExit" }
"emptyDesktopExit=$emptyExit"
