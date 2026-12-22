param(
    [Parameter(Mandatory)][string]$SdkBin,
    [Parameter(Mandatory)][string]$Output
)
$ErrorActionPreference = 'Stop'
$source = $PSScriptRoot
$target = [IO.Path]::GetFullPath($Output)
if (Test-Path -LiteralPath $target) { throw 'Specify an empty output directory.' }
New-Item -ItemType Directory -Path $target | Out-Null
Copy-Item -LiteralPath "$source\DesktopPrimaryMenu.cpp", "$source\build.cmd", "$source\run-probe.ps1" -Destination $target
Push-Location $target
try {
    cmd /d /c build.cmd
    if ($LASTEXITCODE -ne 0) { throw "MSVC exited $LASTEXITCODE" }
} finally { Pop-Location }
New-Item -ItemType Directory -Path "$target\identity", "$target\Assets" | Out-Null
Copy-Item -LiteralPath "$source\AppxManifest.xml" -Destination "$target\identity"
Add-Type -AssemblyName System.Drawing
foreach ($logo in @(@('StoreLogo',50), @('Square150x150Logo',150), @('Square44x44Logo',44))) {
    $bitmap = [System.Drawing.Bitmap]::new([int]$logo[1],[int]$logo[1])
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.Clear([System.Drawing.Color]::SteelBlue)
        $bitmap.Save("$target\Assets\$($logo[0]).png", [System.Drawing.Imaging.ImageFormat]::Png)
    } finally {
        $graphics.Dispose()
        $bitmap.Dispose()
    }
}
# Sparse packages refer to binaries and assets outside the MSIX.
& "$SdkBin\makeappx.exe" pack /d "$target\identity" /p "$target\DeskKit.PrimaryMenuProbe.msix" /nv
if ($LASTEXITCODE -ne 0) { throw "MakeAppx exited $LASTEXITCODE" }
Copy-Item -LiteralPath "$SdkBin\signtool.exe" -Destination $target
Write-Output $target
