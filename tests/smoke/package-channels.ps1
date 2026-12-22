param([Parameter(Mandatory)][string]$Tag, [string]$Publish = "$PSScriptRoot/../../publish")
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$out = (Resolve-Path "$Publish/channels").Path
$version = $Tag.Substring(1)
$url = "https://github.com/iamshen/DeskKit/releases/download/$Tag"
$msi = 'DeskKit-win-x64.msi'
$zip = 'DeskKit-win-x64-portable.zip'
$sha = (Get-FileHash "$Publish/$msi").Hash.ToLowerInvariant()
# Check canonical headers independently. Some runner builds warn even for valid 1.28 URLs.
foreach ($file in Get-ChildItem "$out/winget/*.yaml") {
    $body = (Get-Content $file.FullName -Raw).ReplaceLineEndings("`n")
    $type = [regex]::Match($body,'(?m)^ManifestType: (installer|version|defaultLocale)$').Groups[1].Value
    if (!$type -or !$body.StartsWith("# yaml-language-server: `$schema=https://aka.ms/winget-manifest.$type.1.28.0.schema.json`n")) {
        throw "Invalid WinGet schema header in $file"
    }
}
if (Get-Command winget -ErrorAction SilentlyContinue) {
    $PSNativeCommandUseErrorActionPreference = $false
    $report = winget validate --manifest "$out/winget" --disable-interactivity
    $code = $LASTEXITCODE
    $PSNativeCommandUseErrorActionPreference = $true
    $report
    if ($code) {
        $warnings = @($report -match 'Manifest Warning:')
        if ($code -ne -1978335192 -or $warnings.Count -ne 3 -or
            ($warnings -notmatch 'Manifest Warning: The schema header URL does not match the expected pattern\.')) {
            throw "WinGet validation failed ($code)"
        }
        Write-Warning 'WinGet reported only schema URL warnings. All three canonical headers passed independent checks.'
    }
}
$licenseUrl = "https://github.com/iamshen/DeskKit/blob/$Tag/LICENSE"
$locale = Get-Content "$out/winget/*.locale.zh-CN.yaml"
if ($locale -cnotcontains 'License: MIT' -or $locale -cnotcontains "LicenseUrl: $licenseUrl") {
    throw 'WinGet license mismatch'
}
$yaml = Get-Content "$out/winget/*.installer.yaml" -Raw
if (!$yaml.Contains("InstallerUrl: $url/$msi") -or !$yaml.Contains("InstallerSha256: $sha") -or
    !$yaml.Contains('DESKKIT_MANAGER=winget') -or $yaml -notmatch "ProductCode: '(\{[A-F0-9-]{36}\})'") {
    throw 'WinGet metadata mismatch'
}
$product = $Matches[1]
$scoop = Get-Content "$out/scoop/deskkit.json" -Raw | ConvertFrom-Json
$arch = $scoop.architecture.'64bit'
if ($scoop.license -cne 'MIT' -or $scoop.version -cne $version -or $arch.url -cne "$url/$zip" -or
    $arch.hash -ne (Get-FileHash "$Publish/$zip").Hash -or $scoop.persist -notcontains 'data' -or
    $scoop.shortcuts[0][0] -ne 'DeskKit.exe' -or !$scoop.post_install.Contains('scoop.flag')) {
    throw 'Scoop metadata mismatch'
}
$base, $beta = $version -split '-beta\.'
$package = "$out/deskkit.$base-beta$($beta.PadLeft(2,'0')).nupkg"
$archive = [IO.Compression.ZipFile]::OpenRead($package)
try {
    $reader = [IO.StreamReader]::new($archive.GetEntry('deskkit.nuspec').Open())
    try { $spec = [xml]$reader.ReadToEnd() } finally { $reader.Dispose() }
    if ($spec.package.metadata.licenseUrl -cne $licenseUrl) { throw 'Chocolatey license mismatch' }
    foreach ($action in 'install','uninstall') {
        $entry = $archive.GetEntry("tools/chocolatey$action.ps1")
        $reader = [IO.StreamReader]::new($entry.Open())
        try { $scriptText = $reader.ReadToEnd() } finally { $reader.Dispose() }
        $null = [scriptblock]::Create($scriptText)
        if ($action -eq 'install') {
            if (!$scriptText.Contains("$url/$msi") -or !$scriptText.Contains($sha) -or
                !$scriptText.Contains('DESKKIT_MANAGER=chocolatey')) { throw 'Chocolatey metadata mismatch' }
        } elseif (!$scriptText.Contains($product)) { throw 'Uninstall product mismatch' }
    }
} finally { $archive.Dispose() }
Write-Output "PASS: $Tag WinGet, Scoop, Chocolatey metadata and package contents"
