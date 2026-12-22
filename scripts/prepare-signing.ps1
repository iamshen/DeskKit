param(
    [Parameter(Mandatory)][string]$Directory,
    [Parameter(Mandatory)][string]$Portable,
    [Parameter(Mandatory)][string]$FileVersion,
    [Parameter(Mandatory)][string]$ProductVersion,
    [Parameter(Mandatory)][string]$Publisher,
    [Parameter(Mandatory)][string]$SdkBin
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$menu = "$Directory/menu"
& "$PSScriptRoot/build-primary-menu.ps1" -Output $menu -SdkBin $SdkBin -Version $FileVersion `
    -ProductVersion $ProductVersion -Publisher $Publisher
$cleanup = (New-Item -ItemType Directory "$Directory/cleanup").FullName
Copy-Item "$PSScriptRoot/build-installer-cleanup.cmd", "$PSScriptRoot/InstallerShellCleanup.c", "$menu/SigningVersion.rc" $cleanup
Push-Location $cleanup
try { cmd /d /c build-installer-cleanup.cmd } finally { Pop-Location }

$payload = (New-Item -ItemType Directory "$Directory/request").FullName
foreach ($file in 'DeskKit.exe','deskkit-cli.exe','DeskKit.Guard.exe') {
    Copy-Item -LiteralPath "$Portable/$file" $payload
}
Copy-Item "$menu/DeskKit.DesktopPrimaryMenu.dll","$cleanup/DeskKit.InstallerCleanup.dll","$menu/DeskKit.PrimaryMenu.msix" $payload
foreach ($file in Get-ChildItem $payload -File -Exclude *.msix) {
    $v = $file.VersionInfo
    if ($v.ProductName -cne 'DeskKit' -or $v.ProductVersion -cne $ProductVersion -or
        $v.FileVersionRaw -ne [version]$FileVersion) { throw "Invalid signing metadata for $file" }
}
Write-Output "Unsigned SignPath inputs only: $payload"
