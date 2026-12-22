param(
    [Parameter(Mandatory)][string]$Stage,
    [Parameter(Mandatory)][string]$SdkBin,
    [Parameter(Mandatory)][string]$Publisher,
    [string]$Wix = 'wix'
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$Stage = (Resolve-Path -LiteralPath $Stage).Path
$files = 'DeskKit.exe','deskkit-cli.exe','DeskKit.Guard.exe','DeskKit.InstallerCleanup.dll',
         'DeskKit.DesktopPrimaryMenu.dll','DeskKit.PrimaryMenu.msix'
if (Compare-Object $files @(Get-ChildItem "$Stage/request" -Force | Select-Object -ExpandProperty Name) -CaseSensitive) {
    throw 'Unexpected signing input'
}
$info = (Get-Item "$Stage/request/DeskKit.exe").VersionInfo
foreach ($name in $files.Where({ !$_.EndsWith('.msix') })) {
    $v = (Get-Item "$Stage/request/$name").VersionInfo
    if ($v.ProductName -cne 'DeskKit' -or $v.FileVersionRaw -ne $info.FileVersionRaw -or
        $v.ProductVersion -cne $info.ProductVersion) { throw "Wrong metadata: $name" }
}
$msix = [IO.Compression.ZipFile]::OpenRead("$Stage/request/DeskKit.PrimaryMenu.msix")
try {
    $reader = [IO.StreamReader]::new($msix.GetEntry('AppxManifest.xml').Open())
    try { $xml = [xml]$reader.ReadToEnd() } finally { $reader.Dispose() }
    if ($msix.GetEntry('AppxSignature.p7x') -or $xml.Package.Identity.Publisher -cne $Publisher -or
        $xml.Package.Identity.Version -cne $info.FileVersionRaw.ToString()) { throw 'Wrong MSIX identity' }
} finally { $msix.Dispose() }
$root = "$PSScriptRoot/../../scripts"
$componentConfig = [xml](Get-Content "$root/signpath/components.xml" -Raw)
$zip = $componentConfig.'artifact-configuration'.'zip-file'
$paths = @($zip.'pe-file-set'.include.path) + $zip.'msix-file'.path
if (Compare-Object $files $paths -CaseSensitive) { throw 'SignPath configuration differs from staged files' }
$installerConfig = [xml](Get-Content "$root/signpath/installer.xml" -Raw)
$rule = $installerConfig.'artifact-configuration'.'zip-file'.'msi-file'
if ($rule.path -cne 'DeskKit-win-x64.msi') { throw 'Unexpected MSI signing path' }
try {
    & "$root/assemble-signing.ps1" -Stage $Stage -Signed "$Stage/request" -SdkBin $SdkBin -SignerThumbprint ('0' * 40)
    throw 'Accepted unsigned response'
} catch {
    if ($_.Exception -isnot [System.Management.Automation.NativeCommandExitException] -or
        $_.Exception.ExitCode -ne 1) { throw }
}
if (Test-Path "$Stage/assembled") { throw 'Unexpected output after rejection' }
$temp = [IO.Directory]::CreateTempSubdirectory()
try {
    $dll = "$Stage/request/DeskKit.InstallerCleanup.dll"
    $msi = "$($temp.FullName)/sample.msi"
    python "$root/package-installer.py" --version $info.FileVersionRaw.ToString(3) --portable "$Stage/unsigned.zip" `
        --wix $Wix --cleanup-dll $dll --output $msi
    $installer = New-Object -ComObject WindowsInstaller.Installer
    $db = $installer.OpenDatabase($msi, 0)
    $summary = $db.SummaryInformation(0)
    if ($rule.subject -cne $summary.Property(3) -or $rule.author -cne $summary.Property(4)) {
        throw 'SignPath installer restrictions differ from the MSI'
    }
    foreach ($item in $summary,$db,$installer) { $null = [Runtime.InteropServices.Marshal]::ReleaseComObject($item) }
    & $Wix msi decompile $msi -x "$($temp.FullName)/extract" -o "$($temp.FullName)/sample.wxs"
    if ((Get-FileHash $dll).Hash -ne (Get-FileHash "$($temp.FullName)/extract/Binary/ShellCleanup").Hash) {
        throw 'WiX did not preserve the supplied cleanup DLL'
    }
} finally { $temp.Delete($true) }
Write-Output 'PASS: six unsigned inputs, matching metadata, unsigned response rejected, cleanup DLL preserved'
