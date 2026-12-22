param([string[]]$Cases = @('before','light','dark','scale125','scale150'))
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
 [void][WidgetProbe]::SendMessage($tray,273,9,0)
 $n=Find-Panel DeskKit.Note
 $e=[WidgetProbe]::GetDlgItem($n,302)
 [void][WidgetProbe]::SetText($e,194,1,'离线便签正文')
 Save-Panel $n note
 [void][WidgetProbe]::SendMessage($tray,273,7,0)
 $t=Find-Panel '#32770' '待办'
 $f=[WidgetProbe]::GetDlgItem($t,102)
 [void][WidgetProbe]::SetText($f,12,0,'离线待办内容')
 [void][WidgetProbe]::SendMessage($f,258,13,0)
 Save-Panel $t todo
 [void][WidgetProbe]::SendMessage($tray,273,10,0)
 $c=Find-Panel '#32770' '桌面月历'
 Save-Panel $c calendar
 if($case -ne 'before'){
  [void][WidgetProbe]::PostMessage($c,273,7,0)
  $dialog=Find-Panel '#32770' '新建日程'
  [void][WidgetProbe]::SetText([WidgetProbe]::GetDlgItem($dialog,200),12,0,'项目例会')
  [void][WidgetProbe]::PostMessage([WidgetProbe]::GetDlgItem($dialog,1),245,0,0)
  Start-Sleep -Milliseconds 400
  Save-Panel $c event
  [void][WidgetProbe]::PostMessage($c,273,8,0)
  Save-Panel $c expanded
  [void][WidgetProbe]::SendMessage($c,273,8,0)
  $view=[WidgetProbe]::GetDlgItem($c,12)
  foreach($mode in 1,2){
   [void][WidgetProbe]::SendMessage($view,334,$mode,0)
   [void][WidgetProbe]::SendMessage($c,273,65548,$view.ToInt32())
   Save-Panel $c "view$mode"
  }
  [void][WidgetProbe]::SetText($e,12,0,((1..80|ForEach-Object{"正文第 $_ 行"}) -join [Environment]::NewLine))
  [void][WidgetProbe]::SendMessage($e,0x20a,(-120 -shl 16),0)
  $line=[WidgetProbe]::SendMessage($e,206,0,0)
  "$case wheel=$line style=$([WidgetProbe]::GetWindowLong($e,-16))"|Add-Content C:\results\log.txt
  Save-Panel $n long
  [void][WidgetProbe]::SendMessage($e,256,34,0)
  Save-Panel $n page
  [void][WidgetProbe]::SendMessage($e,177,9999,9999)
  [void][WidgetProbe]::SendMessage($e,183,0,0)
  Save-Panel $n end
  [void][WidgetProbe]::SendMessage($n,274,0x3300,0)
  Save-Panel $n preview
  $preview=[WidgetProbe]::GetDlgItem($n,308)
  if(([WidgetProbe]::GetWindowLong($preview,-16) -band 0x200000) -or ([WidgetProbe]::GetWindowLong($e,-16) -band 0x200000) -or $line -le 0){throw "scroll $case"}
  [void][WidgetProbe]::SendMessage($preview,0x20a,(-120 -shl 16),0)
  Save-Panel $n preview-down
  [void][WidgetProbe]::SetWindowPos($t,[IntPtr]::Zero,0,0,180,410,22)
  Save-Panel $t narrow
  [void][WidgetProbe]::SendMessage($n,274,0x3300,0)
  [void][WidgetProbe]::SendMessage($n,274,0x3200,0)
  Save-Panel $n font12
  [void][WidgetProbe]::SendMessage($n,274,0x3280,0)
  Save-Panel $n font20
  [void][WidgetProbe]::SendMessage($n,273,311,0)
  Save-Panel $n pinned
  [void][WidgetProbe]::SendMessage($n,273,311,0)
  Add-Type -AssemblyName System.Windows.Forms
  $picture=[Drawing.Bitmap]::new("C:\results\$case-calendar.png")
  try{[Windows.Forms.Clipboard]::SetImage($picture)}finally{$picture.Dispose()}
  [void][WidgetProbe]::SendMessage($e,0x302,0,0)
  Save-Panel $n picture
  [void][WidgetProbe]::SendMessage($e,177,0,0)
  [void][WidgetProbe]::SendMessage($e,183,0,0)
  Save-Panel $n first
 }
 [void][WidgetProbe]::SendMessage($tray,273,2,0)
 if(!$p.WaitForExit(6000) -or $p.ExitCode){throw "exit $($p.ExitCode)"}
 Start-Sleep -Milliseconds 500
}
$ErrorActionPreference='Continue'
& C:\fixture\python\python.exe -B -X utf8 C:\fixture\tests\calendar-desktop-style.py --app C:\light\DeskKit.exe --png C:\results\month.png *> C:\results\calendar.txt
$calendarExit=$LASTEXITCODE
& C:\fixture\python\python.exe -B -X utf8 C:\fixture\tests\todo-desktop-layout.py --package C:\light *> C:\results\todo.txt
$ErrorActionPreference='Stop'
if($calendarExit -or $LASTEXITCODE -or !$line){throw "calendar=$calendarExit todo=$LASTEXITCODE wheel=$line"}
'PASS'|Set-Content C:\results\status.txt
}catch{($_|Out-String)+$_.ScriptStackTrace|Set-Content C:\results\status.txt -Encoding utf8}finally{shutdown.exe /s /t 0}
