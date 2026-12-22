param([string]$Fixture='C:\fixture',[string]$Results='C:\results')
$ErrorActionPreference='Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount') { throw 'Guest only' }
$env:DESKKIT_TEST_APP = Join-Path $env:LOCALAPPDATA 'Programs\DeskKit\DeskKit.exe'
Add-Type -AssemblyName System.Drawing
$lnk=Join-Path ([Environment]::GetFolderPath('Programs')) 'DeskKit.lnk'
if(!(Test-Path $lnk)){throw 'Start Menu link missing'}
$target=(New-Object -ComObject WScript.Shell).CreateShortcut($lnk).TargetPath
if($target -ne $env:DESKKIT_TEST_APP){ throw "wrong target $target" }
$icon=[Drawing.Icon]::ExtractAssociatedIcon($target)
$icon.ToBitmap().Save("$Results\installed-icon.png",[Drawing.Imaging.ImageFormat]::Png)
$icon.Dispose()
"Link $lnk -> $target" | Out-File "$Results\icon-check.txt" -Encoding utf8
& "$Fixture\tray.ps1" -Exe $target -OpenOverflowInSandbox | Out-File "$Results\icon-check.txt" -Append -Encoding utf8
