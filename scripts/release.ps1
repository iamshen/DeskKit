param([Parameter(Mandatory)][string]$Tag, [string]$Wix = 'wix', [switch]$ValidateOnly,
      [string]$SigningDirectory, [string]$Publisher, [string]$SdkBin)
$ErrorActionPreference = 'Stop'
if ($Tag -cnotmatch '\Av(0|[1-9][0-9]{0,2})\.(0|[1-9][0-9]{0,2})\.(0|[1-9][0-9]{0,2})-beta\.([1-9][0-9]?)\z' -or
    [int]$Matches[1] -gt 255 -or [int]$Matches[2] -gt 255 -or [int]$Matches[3] -gt 654) {
    throw "Invalid beta release tag: $Tag"
}
if (($Publisher -or $SdkBin) -and !$SigningDirectory) { throw 'Signing preparation requires a new SigningDirectory' }
if ($ValidateOnly) { return }
$env:DeskKitBeta = 'true'
$env:Version = $Tag.Substring(1)
$build = 100 * [int]$Matches[3] + [int]$Matches[4]
$msiVersion = "$($Matches[1]).$($Matches[2]).$build"
$env:FileVersion = "$msiVersion.0"
$PSNativeCommandUseErrorActionPreference = $true
Set-Location "$PSScriptRoot/.."
$zip = 'publish/DeskKit-win-x64-portable.zip'
$msi = 'publish/DeskKit-win-x64.msi'
if ($SigningDirectory) {
    if (!$Publisher -or !$SdkBin) { throw 'Signing preparation requires Publisher and SdkBin' }
    $SigningDirectory = (New-Item -ItemType Directory -Path $SigningDirectory -ErrorAction Stop).FullName
    $zip = Join-Path $SigningDirectory 'unsigned.zip'
}
python scripts/package-portable.py --output $zip
$stage = [IO.Directory]::CreateTempSubdirectory()
try {
    Expand-Archive -LiteralPath $zip -DestinationPath $stage.FullName
    $productVersion = (Get-Item (Join-Path $stage.FullName 'DeskKit.exe')).VersionInfo.ProductVersion
    foreach ($file in 'DeskKit.exe','deskkit-cli.exe','DeskKit.Guard.exe') {
        $binary = Join-Path $stage.FullName $file
        if ($file -ne 'DeskKit.Guard.exe') { python scripts/checks/app-icon.py $binary }
        $info = (Get-Item $binary).VersionInfo
        if ($info.ProductName -cne 'DeskKit' -or $info.ProductVersion -cne $productVersion -or
            $info.FileVersionRaw -ne [version]$env:FileVersion -or $info.ProductVersion.Split("+")[0] -cne $env:Version) { throw "Version mismatch in $file" }
    }
    if ($SigningDirectory) {
        & "$PSScriptRoot/prepare-signing.ps1" -Directory $SigningDirectory -Portable $stage.FullName `
            -FileVersion $env:FileVersion -ProductVersion $productVersion -Publisher $Publisher -SdkBin $SdkBin
        return
    }
} finally {
    $stage.Delete($true)
}
python scripts/package-installer.py --version $msiVersion --portable $zip --wix $Wix --output $msi
Get-FileHash $zip,$msi | ForEach-Object { "$($_.Hash.ToLowerInvariant())  $(Split-Path $_.Path -Leaf)" } |
    Set-Content publish/SHA256SUMS.txt -Encoding ascii
