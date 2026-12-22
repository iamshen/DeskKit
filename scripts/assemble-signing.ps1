param(
    [Parameter(Mandatory)][string]$Stage,
    [Parameter(Mandatory)][string]$Signed,
    [Parameter(Mandatory)][string]$SdkBin,
    [Parameter(Mandatory)][ValidatePattern('\A[0-9A-Fa-f]{40}\z')][string]$SignerThumbprint,
    [string]$Wix = 'wix'
)
# Assemble only the first signing response. The resulting MSI still needs signing.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$Stage = (Resolve-Path -LiteralPath $Stage).Path
$Signed = (Resolve-Path -LiteralPath $Signed).Path
$names = 'DeskKit.exe','deskkit-cli.exe','DeskKit.Guard.exe','DeskKit.InstallerCleanup.dll',
         'DeskKit.DesktopPrimaryMenu.dll','DeskKit.PrimaryMenu.msix'
if (Compare-Object $names @(Get-ChildItem -LiteralPath $Signed -Force | Select-Object -ExpandProperty Name) -CaseSensitive) {
    throw 'Unexpected signing response contents'
}
$app = (Get-Item -LiteralPath "$Stage/request/DeskKit.exe").VersionInfo
foreach ($name in $names) {
    $path = Join-Path $Signed $name
    & "$SdkBin/signtool.exe" verify /pa /tw /sha1 $SignerThumbprint $path
    if ($LASTEXITCODE -ne 0) { throw "Signature verification failed: $name" }
    if ($name.EndsWith('.msix')) {
        $package = [IO.Compression.ZipFile]::OpenRead($path)
        try {
            $reader = [IO.StreamReader]::new($package.GetEntry('AppxManifest.xml').Open())
            try { $actual = [xml]$reader.ReadToEnd() } finally { $reader.Dispose() }
        } finally { $package.Dispose() }
        $expected = [xml](Get-Content -LiteralPath "$Stage/menu/identity/AppxManifest.xml" -Raw)
        if ($actual.Package.Identity.Publisher -cne $expected.Package.Identity.Publisher) {
            throw 'Unexpected MSIX publisher'
        }
    } else {
        $info = (Get-Item -LiteralPath $path).VersionInfo
        if ($info.ProductName -cne 'DeskKit' -or $info.ProductVersion -cne $app.ProductVersion -or
            $info.FileVersionRaw -ne $app.FileVersionRaw) { throw "Unexpected signed version: $name" }
    }
}
$out = (New-Item -ItemType Directory -Path "$Stage/assembled").FullName
$zip = "$out/DeskKit-win-x64-portable.zip"
$work = [IO.Directory]::CreateTempSubdirectory()
try {
    Expand-Archive -LiteralPath "$Stage/unsigned.zip" -DestinationPath $work.FullName
    foreach ($name in $names.Where({ $_.EndsWith('.exe') })) {
        Copy-Item -LiteralPath "$Signed/$name" -Destination $work.FullName -Force
    }
    [IO.Compression.ZipFile]::CreateFromDirectory($work.FullName, $zip)
} finally { $work.Delete($true) }
python "$PSScriptRoot/package-installer.py" --version $app.FileVersionRaw.ToString(3) --portable $zip `
    --cleanup-dll "$Signed/DeskKit.InstallerCleanup.dll" --identity-msix "$Signed/DeskKit.PrimaryMenu.msix" `
    --identity-dll "$Signed/DeskKit.DesktopPrimaryMenu.dll" --identity-assets "$Stage/menu/Assets" `
    --wix $Wix --output "$out/DeskKit-win-x64.msi"
Write-Output 'MSI is unsigned. Submit only the MSI for the second signing request.'
