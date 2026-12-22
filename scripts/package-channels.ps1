param([Parameter(Mandatory)][string]$Tag, [string]$Publish = "$PSScriptRoot/../publish")
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
& "$PSScriptRoot/release.ps1" -Tag $Tag -ValidateOnly
$version = $Tag.Substring(1)
$base, $beta = $version -split '-beta\.'
$parts = [version]$base
$display = "$($parts.Major).$($parts.Minor).$(100 * $parts.Build + [int]$beta)"
# Chocolatey uses SemVer 1. Pad the suffix so beta10 sorts after beta09.
$chocoVersion = "$base-beta$($beta.PadLeft(2, '0'))"
$homePage = 'https://github.com/iamshen/DeskKit'
$url = "$homePage/releases/download/$Tag"
$msi = 'DeskKit-win-x64.msi'
$zip = 'DeskKit-win-x64-portable.zip'
$root = (Resolve-Path $Publish).Path
$sums = @(Get-Content "$root/SHA256SUMS.txt")
$hash = @{}
foreach ($file in $msi,$zip) {
    $hash[$file] = (Get-FileHash "$root/$file").Hash.ToLowerInvariant()
    if ($sums.Count -ne 2 -or $sums -cnotcontains "$($hash[$file])  $file") { throw "Bad SHA256: $file" }
}

$installer = New-Object -ComObject WindowsInstaller.Installer
$db = $installer.OpenDatabase((Join-Path $root $msi), 0)
function Read-MsiProperty([string]$Name) {
    $view = $db.OpenView("SELECT ``Value`` FROM ``Property`` WHERE ``Property``='$Name'")
    $null = $view.Execute()
    $view.Fetch().StringData(1)
}
if ((Read-MsiProperty ProductVersion) -ne $display) { throw 'MSI version mismatch' }
$product = Read-MsiProperty ProductCode
$upgrade = Read-MsiProperty UpgradeCode

$out = "$root/channels"
$id = 'iamshen.DeskKit.Beta'
New-Item -ItemType Directory -Force "$out/winget","$out/scoop","$out/chocolatey/tools" | Out-Null
$header = "PackageIdentifier: $id`nPackageVersion: $version"
$schema = 'ManifestVersion: 1.28.0'
@"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.version.1.28.0.schema.json
$header
DefaultLocale: zh-CN
ManifestType: version
$schema
"@ | Set-Content "$out/winget/$id.yaml"
@"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.defaultLocale.1.28.0.schema.json
$header
PackageLocale: zh-CN
Publisher: DeskKit
PublisherUrl: https://github.com/iamshen
PackageName: DeskKit
PackageUrl: $homePage
License: MIT
LicenseUrl: $homePage/blob/$Tag/LICENSE
ShortDescription: Windows 桌面文件整理工具，提供便签、待办、日历和快速搜索。
ReleaseNotesUrl: $homePage/releases/tag/$Tag
ManifestType: defaultLocale
$schema
"@ | Set-Content "$out/winget/$id.locale.zh-CN.yaml"
@"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.installer.1.28.0.schema.json
$header
InstallerType: wix
Scope: user
InstallerSwitches:
  Custom: DESKKIT_MANAGER=winget
AppsAndFeaturesEntries:
- DisplayName: DeskKit
  DisplayVersion: $display
  ProductCode: '$product'
  UpgradeCode: '$upgrade'
Installers:
- Architecture: x64
  InstallerUrl: $url/$msi
  InstallerSha256: $($hash[$msi])
  ProductCode: '$product'
ManifestType: installer
$schema
"@ | Set-Content "$out/winget/$id.installer.yaml"

[ordered]@{
    version = $version
    description = 'Windows desktop organizer with notes, tasks and calendar'
    homepage = $homePage
    license = 'MIT'
    architecture = @{ '64bit' = @{ url = "$url/$zip"; hash = $hash[$zip] } }
    shortcuts = ,@('DeskKit.exe','DeskKit')
    persist = @('data','cache')
    post_install = 'New-Item -ItemType File -Force "$dir\scoop.flag" | Out-Null'
} | ConvertTo-Json -Depth 6 | Set-Content "$out/scoop/deskkit.json"

@"
<?xml version="1.0" encoding="utf-8"?>
<package>
  <metadata>
    <id>deskkit</id>
    <version>$chocoVersion</version>
    <title>DeskKit</title>
    <authors>iamshen</authors>
    <projectUrl>$homePage</projectUrl>
    <licenseUrl>$homePage/blob/$Tag/LICENSE</licenseUrl>
    <packageSourceUrl>$homePage/blob/$Tag/scripts/package-channels.ps1</packageSourceUrl>
    <bugTrackerUrl>$homePage/issues</bugTrackerUrl>
    <releaseNotes>$homePage/releases/tag/$Tag</releaseNotes>
    <tags>desktop organizer notes calendar windows x64</tags>
    <summary>Desktop organizer for Windows x64</summary>
    <description>DeskKit organizes desktop files into groups and includes sticky notes, tasks, a calendar and quick search. This beta installs for the current user. Exit DeskKit before upgrading.</description>
  </metadata>
  <files><file src="tools\*.ps1" target="tools" /></files>
</package>
"@ | Set-Content "$out/chocolatey/deskkit.nuspec"
@"
`$ErrorActionPreference = 'Stop'
if ((Get-OSArchitectureWidth) -ne 64) { throw 'DeskKit requires Windows x64' }
`$packageArgs = @{
    packageName = 'deskkit'
    fileType = 'msi'
    url64bit = '$url/$msi'
    checksum64 = '$($hash[$msi])'
    checksumType64 = 'sha256'
    silentArgs = '/qn /norestart DESKKIT_MANAGER=chocolatey'
    validExitCodes = @(0, 3010)
}
Install-ChocolateyPackage @packageArgs
"@ | Set-Content "$out/chocolatey/tools/chocolateyinstall.ps1"
@"
`$ErrorActionPreference = 'Stop'
Uninstall-ChocolateyPackage -PackageName 'deskkit' -FileType 'msi' -SilentArgs '$product /qn /norestart' -ValidExitCodes @(0, 1605, 1614, 3010) -File ''
"@ | Set-Content "$out/chocolatey/tools/chocolateyuninstall.ps1"
choco pack "$out/chocolatey/deskkit.nuspec" --output-directory "$out"
