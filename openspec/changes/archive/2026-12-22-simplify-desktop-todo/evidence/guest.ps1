param([string[]]$Cases = @('light','dark'))
$ErrorActionPreference='Stop'
if($env:USERNAME -ne 'WDAGUtilityAccount'){throw 'Sandbox only'}
try {
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Text;
using System.Runtime.InteropServices;
public class WidgetProbe {
 [DllImport("user32")] public static extern bool PostMessage(IntPtr h,int m,int w,int l);
 [DllImport("user32")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,int flags);
 public delegate bool Visit(IntPtr h,IntPtr arg);
 [DllImport("user32")] static extern bool EnumWindows(Visit f,IntPtr a);
 [DllImport("user32")] static extern bool EnumChildWindows(IntPtr h,Visit f,IntPtr a);
 [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
 [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
 [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
 [DllImport("user32")] public static extern IntPtr GetDlgItem(IntPtr h,int id);
 [DllImport("user32")] public static extern int GetWindowLong(IntPtr h,int n);
 [DllImport("user32")] public static extern int GetDpiForWindow(IntPtr h);
 [DllImport("user32")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr v);
 [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h,[Out]int[] bounds);
 [DllImport("user32",CharSet=CharSet.Unicode)] public static extern int SendMessage(IntPtr h,int m,int w,int l);
 [DllImport("user32",CharSet=CharSet.Unicode,EntryPoint="SendMessageW")] public static extern int SetText(IntPtr h,int m,int w,string s);
 public static IntPtr Find(uint pid,string cls,string title){
  IntPtr found=IntPtr.Zero;
  Visit check=delegate(IntPtr h,IntPtr a){
   uint p;GetWindowThreadProcessId(h,out p);if(p!=pid)return true;
   var s=new StringBuilder(256);GetClassName(h,s,256);if(s.ToString()!=cls)return true;
   if(title!=""){GetWindowText(h,s,256);if(s.ToString()!=title)return true;}
   found=h;return false;};
  EnumWindows(delegate(IntPtr h,IntPtr a){if(!check(h,a))return false;EnumChildWindows(h,check,a);return found==IntPtr.Zero;},IntPtr.Zero);
  return found;
 }
}
'@
[void][WidgetProbe]::SetThreadDpiAwarenessContext([IntPtr](-4))
function Find-Panel($cls,$title=''){
 for($i=0;$i -lt 80;$i++){
  $h=[WidgetProbe]::Find($p.Id,$cls,$title)
  if($h -ne [IntPtr]::Zero){return $h}
  Start-Sleep -Milliseconds 100
 }
 throw "Missing $cls $title exited=$($p.HasExited)"
}
function Save-Panel($h,$name){
 Start-Sleep -Milliseconds 450
 $v=New-Object int[] 4
 if(![WidgetProbe]::GetWindowRect($h,$v)){throw $name}
 "$case $name $v dpi=$([WidgetProbe]::GetDpiForWindow($h))"|Add-Content C:\results\log.txt
 $b=[Drawing.Bitmap]::new(($v[2]-$v[0]),($v[3]-$v[1]))
 $g=[Drawing.Graphics]::FromImage($b)
 try{
  for($attempt=0;$attempt -lt 5;$attempt++){
   try{$g.CopyFromScreen($v[0],$v[1],0,0,$b.Size);break}
   catch{if($attempt -eq 4){throw};Start-Sleep -Milliseconds 500}
  }
  $b.Save("C:\results\$case-$name.png",[Drawing.Imaging.ImageFormat]::Png)}finally{$g.Dispose();$b.Dispose()}
}
Start-Sleep -Seconds 5
foreach($case in $Cases){
 if($case -like 'scale*'){
  & C:\fixture\python\python.exe -B C:\fixture\scale.py $case >> C:\results\scale.txt
  if($LASTEXITCODE){continue}
  Start-Sleep -Seconds 1
 }
 $key='HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'
 if(!(Test-Path $key)){New-Item $key -Force|Out-Null}
 New-ItemProperty $key AppsUseLightTheme -PropertyType DWord -Value ([int]($case -ne 'dark')) -Force|Out-Null
 $src=if($case -eq 'before'){'before'}else{'after'}
 Copy-Item "C:\fixture\$src" "C:\$case" -Recurse
 $p=Start-Process "C:\$case\DeskKit.exe" -WorkingDirectory "C:\$case" -PassThru
 $tray=Find-Panel DeskKit.Tray
 Start-Sleep -Milliseconds 800
 [void][WidgetProbe]::SendMessage($tray,273,7,0)
 $t=Find-Panel '#32770' '待办'
 $f=[WidgetProbe]::GetDlgItem($t,102)
 $list=[WidgetProbe]::GetDlgItem($t,104)
 if($case -eq 'dark'){[void][WidgetProbe]::SetWindowPos($t,[IntPtr]::Zero,120,100,340,410,20)}
 Save-Panel $t empty
 foreach($name in '整理本周项目进展','确认设计评审时间','给绿植浇水','更新团队周报','预约周五的会议室'){
  [void][WidgetProbe]::SetText($f,12,0,$name)
  [void][WidgetProbe]::SendMessage($f,258,13,0)
 }
 Save-Panel $t tasks
 [void][WidgetProbe]::PostMessage($t,273,112,0)
 Start-Sleep -Milliseconds 350
 $popup=[WidgetProbe]::Find($p.Id,'#32768','')
 if($popup -ne [IntPtr]::Zero){Save-Panel $popup menu}
 [void][WidgetProbe]::PostMessage($t,31,0,0)
 Start-Sleep -Milliseconds 400
 [void][WidgetProbe]::SendMessage($list,390,2,0)
 [void][WidgetProbe]::SendMessage($list,256,32,0)
 Save-Panel $t check
 [void][WidgetProbe]::SetText($f,12,0,'准备明天的演示')
 Save-Panel $t typing
 [void][WidgetProbe]::SendMessage([WidgetProbe]::GetDlgItem($t,114),245,0,0)
 [void][WidgetProbe]::SetWindowPos($t,[IntPtr]::Zero,0,0,180,410,22)
 Save-Panel $t narrow
 if($case -eq 'light'){[void][WidgetProbe]::SendMessage($t,16,0,0)}
 [void][WidgetProbe]::PostMessage($tray,273,2,0)
 if(!$p.WaitForExit(12000) -or $p.ExitCode){throw "exit $case $($p.ExitCode) $($p.MainWindowTitle) $($p.Responding)"}
 Start-Sleep -Milliseconds 500
}
$ErrorActionPreference='Continue'
& C:\fixture\python\python.exe -B -X utf8 C:\fixture\tests\calendar-desktop-style.py --app C:\light\DeskKit.exe --png C:\results\month.png *> C:\results\calendar.txt
$calendarExit=$LASTEXITCODE
& C:\fixture\python\python.exe -B -X utf8 C:\fixture\tests\todo-desktop-layout.py --package C:\light *> C:\results\todo.txt
$ErrorActionPreference='Stop'
if($calendarExit -or $LASTEXITCODE ){throw "calendar=$calendarExit todo=$LASTEXITCODE"}
'PASS'|Set-Content C:\results\status.txt
}catch{($_|Out-String)+$_.ScriptStackTrace|Set-Content C:\results\status.txt -Encoding utf8}finally{shutdown.exe /s /t 0}
