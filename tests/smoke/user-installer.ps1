param([Parameter(Mandatory)][string]$Msi, [string]$Portable)
$ErrorActionPreference = 'Stop'
$package = (Resolve-Path -LiteralPath $Msi).Path
$installer = New-Object -ComObject WindowsInstaller.Installer
$database = $installer.OpenDatabase($package, 0)
function Read-Column([string]$query) {
    $view = $database.OpenView($query)
    [void]$view.Execute()
    while ($row = $view.Fetch()) { $row.StringData(1) }
    [void]$view.Close()
}
if ((Read-Column 'SELECT `Value` FROM `Property` WHERE `Property`=''ALLUSERS''')) { throw 'Unexpected machine-wide scope' }
if (!(Read-Column 'SELECT `UpgradeCode` FROM `Upgrade`')) { throw 'Missing upgrade relationship' }
if ((Read-Column 'SELECT `Target` FROM `Shortcut`') -ne '[#App]') { throw 'Start menu shortcut target incorrect' }
if ((Read-Column 'SELECT `Cabinet` FROM `Media`') -notlike '#*') { throw 'Missing embedded cabinet' }
$stage = [IO.Directory]::CreateTempSubdirectory('DeskKit-msi-test-').FullName
try {
    $arguments = '/a "{0}" /qn TARGETDIR="{1}" /norestart' -f $package, $stage
    $process = Start-Process msiexec.exe -WindowStyle Hidden -ArgumentList $arguments -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "Administrative extraction failed: $($process.ExitCode)" }
    $cli = @(Get-ChildItem -LiteralPath $stage -Recurse -Filter deskkit-cli.exe)
    if ($cli.Count -ne 1) { throw 'Expected exactly one extracted CLI' }
    $actual = @(Get-ChildItem -LiteralPath $cli[0].DirectoryName -File | Sort-Object Name | ForEach-Object Name)
    $expected = @('DeskKit.exe','DeskKit.Guard.exe','deskkit-cli.exe','e_sqlite3.dll') | Sort-Object
    $identity = @('DeskKit.DesktopPrimaryMenu.dll','DeskKit.PrimaryMenu.msix')
    $usesIdentity = $actual -contains 'DeskKit.PrimaryMenu.msix'
    $expectedFiles = if ($usesIdentity) { ($expected + $identity) | Sort-Object } else { $expected }
    if (Compare-Object $actual $expectedFiles) { throw 'Unexpected installed payload' }
    if ($usesIdentity) {
        $assets = @('StoreLogo.png','Square150x150Logo.png','Square44x44Logo.png') | Sort-Object
        $actualAssets = @(Get-ChildItem -LiteralPath (Join-Path $cli[0].DirectoryName 'Assets') -File | ForEach-Object Name | Sort-Object)
        if (Compare-Object $actualAssets $assets) { throw 'Unexpected desktop menu identity assets' }
        $identityArchive = [IO.Compression.ZipFile]::OpenRead((Join-Path $cli[0].DirectoryName 'DeskKit.PrimaryMenu.msix'))
        try {
            if (!$identityArchive.GetEntry('AppxSignature.p7x')) { throw 'Unsigned identity embedded in MSI' }
        } finally { $identityArchive.Dispose() }
        'PASS: optional desktop menu identity components and signature present'
    }
    if ($Portable) {
        $archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Portable).Path)
        try {
            $archiveNames = @($archive.Entries | ForEach-Object FullName | Sort-Object)
            if (Compare-Object ($expected + 'portable.flag' | Sort-Object) $archiveNames) {
                throw 'Unexpected portable ZIP contents'
            }
            foreach ($name in $expected) {
                $stream = $archive.GetEntry($name).Open()
                try { $zipHash = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash }
                finally { $stream.Dispose() }
                $installed = Join-Path $cli[0].DirectoryName $name
                if ((Get-FileHash -LiteralPath $installed -Algorithm SHA256).Hash -ne $zipHash) {
                    throw "Payload mismatch between MSI and portable ZIP: $name"
                }
            }
            'PASS: all four MSI payload hashes match the portable ZIP'
        } finally { $archive.Dispose() }
    }
    $data = New-Item -ItemType Directory -Path (Join-Path $stage 'temporary-data')
    & $cli[0].FullName --todo $data.FullName add default '安装包验证' | Out-Null
    if ($LASTEXITCODE) { throw 'Native CLI failed' }
    $rows = & $cli[0].FullName --todo $data.FullName list default | ConvertFrom-Json
    if ($rows.Content -ne '安装包验证') { throw 'SQLite round trip failed' }
    "PASS: embedded cabinet, per-user metadata, upgrade and shortcut tables, extraction, native CLI and SQLite"
} finally {
    $resolved = (Resolve-Path -LiteralPath $stage).Path
    if ([IO.Path]::GetDirectoryName($resolved) -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath()) -and [IO.Path]::GetFileName($resolved).StartsWith('DeskKit-msi-test-')) {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
