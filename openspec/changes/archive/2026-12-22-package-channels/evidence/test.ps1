$ErrorActionPreference='Stop'
function Invoke-Msi([string]$Params) {
    $proc=Start-Process msiexec.exe -ArgumentList "$Params /qn /norestart" -Wait -PassThru -WindowStyle Hidden
    "$Params exit=$($proc.ExitCode)" | Add-Content C:\out\result.txt
    if ($proc.ExitCode) {throw 'msi failed'}
}
try {
    Invoke-Msi '/i C:\in\old.msi'
    foreach ($source in 'winget','chocolatey','direct') {
        $arg=if ($source -ne 'direct') {"DESKKIT_MANAGER=$source"} else {''}
        Invoke-Msi "/i C:\in\new.msi $arg"
        $manager=(Get-ItemProperty HKCU:\Software\DeskKit\Installer).Manager
        if ($manager -ne $source) {throw "Unexpected manager $manager"}
        $exe="$env:LOCALAPPDATA\Programs\DeskKit\DeskKit.exe"
        if ((Get-Item $exe).VersionInfo.FileVersionRaw -ne [version]'1.0.2203.0') {throw 'version'}
        Invoke-Msi '/x C:\in\new.msi'
        if (Test-Path $exe) {throw 'not removed'}
    }
    $dir='C:\portable'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory('C:\in\new.zip',$dir)
    $manifest=Get-Content C:\in\deskkit.json -Raw | ConvertFrom-Json
    & ([scriptblock]::Create($manifest.post_install))
    if (!(Test-Path "$dir\scoop.flag")) {throw 'no scoop flag'}
    'PASS' | Add-Content C:\out\result.txt
} catch { "$_ $($_.ScriptStackTrace)" | Add-Content C:\out\result.txt }
finally { shutdown.exe /s /t 0 /f }
