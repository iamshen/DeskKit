param(
    [Parameter(Mandatory)][string]$SdkBin,
    [Parameter(Mandatory)][string]$Output,
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$Publisher,
    [string]$Assets = (Join-Path $PSScriptRoot '..\src\DeskKit.App\Assets'),
    [string]$ProductVersion = $Version
)
$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot '..\src\DeskKit.Shell\ContextMenu\Native'
$target = [IO.Path]::GetFullPath($Output)
if (Test-Path -LiteralPath $target) { throw 'Specify a new output directory.' }
New-Item -ItemType Directory -Path $target | Out-Null
Copy-Item -LiteralPath "$source\DesktopPrimaryMenu.cpp", "$source\build.cmd" -Destination $target
& "$PSScriptRoot/write-signing-version.ps1" -Directory $target -FileVersion $Version -ProductVersion $ProductVersion
Push-Location $target
try {
    cmd /d /c build.cmd
    if ($LASTEXITCODE -ne 0) { throw "MSVC exited $LASTEXITCODE" }
} finally { Pop-Location }
New-Item -ItemType Directory -Path "$target\identity", "$target\Assets" | Out-Null
[xml]$manifest = Get-Content -LiteralPath "$source\AppxManifest.xml" -Raw
$manifest.Package.Identity.Publisher = $Publisher
$manifest.Package.Identity.Version = $Version
$manifest.Save("$target\identity\AppxManifest.xml")
foreach ($name in @('StoreLogo.png','Square150x150Logo.png','Square44x44Logo.png')) {
    Copy-Item -LiteralPath (Join-Path $Assets $name) -Destination "$target\Assets"
}
& "$SdkBin\makeappx.exe" pack /d "$target\identity" /p "$target\DeskKit.PrimaryMenu.msix" /nv
if ($LASTEXITCODE -ne 0) { throw "MakeAppx exited $LASTEXITCODE" }
Write-Output "Sign $target\DeskKit.PrimaryMenu.msix with the publisher's trusted code-signing key before packaging."
