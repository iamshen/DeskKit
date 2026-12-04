param(
    [string]$Cli = "$PSScriptRoot/../../src/DeskKit.Cli/bin/Release/net11.0-windows/win-x64/publish/deskkit-cli.exe"
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$published = (Resolve-Path -LiteralPath $Cli).Path
$sandbox = [IO.Directory]::CreateTempSubdirectory('deskkit-layout-smoke-')
$tempRoot = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath([IO.Path]::GetTempPath()))
if ($sandbox.Parent.FullName -ne $tempRoot -or
    !$sandbox.Name.StartsWith('deskkit-layout-smoke-')) {
    throw "Unexpected smoke directory $($sandbox.FullName)."
}

try {
    $temporaryCli = Join-Path $sandbox.FullName 'deskkit-cli.exe'
    Copy-Item -LiteralPath $published -Destination $temporaryCli
    New-Item -Path $sandbox.FullName -Name 'portable.flag' -ItemType File | Out-Null
    $data = New-Item -Path $sandbox.FullName -Name 'data' -ItemType Directory
    $layout = Join-Path $data.FullName 'layout.json'
    @'
{
  "version": 2, "unknown_root": {"nested": "keep"},
  "displays": [
    {
      "device_id": "\\\\.\\DISPLAY1", "resolution": {"width": 2560, "height": 1440},
      "dpi_scale": 1.25, "fences": [
        {"id": "docs", "rect": {"x": 100, "y": 80, "width": 320, "height": 450, "custom": true},
         "tabs": [{"tab_id": "main", "target_path": "desktop://documents", "custom_tab": 17}]}
      ]
    },
    {"device_id": "\\\\.\\DISPLAY1", "resolution": {"width": 1920, "height": 1080}, "fences": []}
  ]
}
'@ | Set-Content -LiteralPath $layout -Encoding utf8BOM -NoNewline

    $before = (Get-FileHash -LiteralPath $layout).Hash
    $report = & $temporaryCli --check-layout
    if ($LASTEXITCODE -ne 0 -or $report -ne 'snapshots=2' -or (Get-FileHash -LiteralPath $layout).Hash -ne $before) {
        throw 'The product could not inspect the portable layout without changing it.'
    }
    Write-Output "CHECK_LAYOUT exit=0 $report"

    $report = & $temporaryCli --set-fence-bounds '\\.\DISPLAY1' 2560 1440 docs -40 32.5 360 420
    if ($LASTEXITCODE -ne 0 -or $report -ne 'saved=docs') {
        throw 'The product could not save the selected fence.'
    }
    $saved = Get-Content -LiteralPath $layout -Raw | ConvertFrom-Json
    $fence = $saved.displays[0].fences[0]
    if ($fence.rect.x -ne -40 -or $fence.rect.y -ne 32.5 -or $fence.rect.width -ne 360 -or $fence.rect.height -ne 420 -or
        !$fence.rect.custom -or $fence.tabs[0].custom_tab -ne 17 -or $saved.unknown_root.nested -ne 'keep' -or
        $saved.displays[1].resolution.width -ne 1920 -or @(Get-ChildItem -LiteralPath $data).Count -ne 1) {
        throw 'Saved layout values or unrelated fields differ from the expected values.'
    }
    Write-Output "SET_FENCE_BOUNDS exit=0 $report x=$($fence.rect.x) y=$($fence.rect.y) preserved=unknown-fields-and-other-resolution"

    Set-Content -LiteralPath $layout -Value '{"version":2,"displays":[' -Encoding utf8NoBOM -NoNewline
    $damaged = (Get-FileHash -LiteralPath $layout).Hash
    $diagnostic = & $temporaryCli --set-fence-bounds '\\.\DISPLAY1' 2560 1440 docs 0 0 100 100 2>&1
    if ($LASTEXITCODE -ne 2 -or "$diagnostic" -notlike '*layout.json*' -or
        (Get-FileHash -LiteralPath $layout).Hash -ne $damaged) {
        throw 'The product did not report and preserve the corrupt file.'
    }
    Write-Output 'CORRUPT_LAYOUT exit=2 preserved=original-bytes'
}
finally {
    Remove-Item -LiteralPath $sandbox.FullName -Recurse -Force
}
