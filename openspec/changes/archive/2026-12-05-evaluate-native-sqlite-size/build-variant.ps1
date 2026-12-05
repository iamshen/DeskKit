param(
    [Parameter(Mandatory)] [string] $WorkDirectory,
    [Parameter(Mandatory)] [ValidateSet('O1', 'O2')] [string] $Optimization,
    [switch] $WithoutPackageResources
)

$ErrorActionPreference = 'Stop'
$work = (Resolve-Path -LiteralPath $WorkDirectory).Path
if (!(Get-Command cl.exe -ErrorAction SilentlyContinue)) {
    throw 'Run from an x64 Native Tools PowerShell or developer command prompt.'
}

$defines = @(
    'SQLITE_DEFAULT_FOREIGN_KEYS=1',
    'SQLITE_DQS=0',
    'SQLITE_ENABLE_COLUMN_METADATA',
    'SQLITE_ENABLE_FTS3',
    'SQLITE_ENABLE_FTS3_PARENTHESIS',
    'SQLITE_ENABLE_FTS4',
    'SQLITE_ENABLE_FTS5',
    'SQLITE_ENABLE_GEOPOLY',
    'SQLITE_ENABLE_MATH_FUNCTIONS',
    'SQLITE_ENABLE_PREUPDATE_HOOK',
    'SQLITE_ENABLE_RTREE',
    'SQLITE_ENABLE_SESSION',
    'SQLITE_ENABLE_SNAPSHOT',
    'SQLITE_LIKE_DOESNT_MATCH_BLOBS'
) | ForEach-Object { '/D' + $_ }

$optName = $Optimization.ToLowerInvariant()
$variant = if ($WithoutPackageResources) { "guarded-$optName" } else { "resourced-$optName" }
$outputFolder = New-Item -ItemType Directory -Path (Join-Path $work $variant) -Force
$resource = @()
$link = @('/link', '/guard:cf', "/DEF:$PSScriptRoot/sqlite.def", "/OUT:$($outputFolder.FullName)/e_sqlite3.dll", '/Brepro')
$sources = @('sqlite-amalgamation-3530400\sqlite3.c', 'package-stubs.c')

Push-Location -LiteralPath $work
try {
    Copy-Item -LiteralPath "$PSScriptRoot/package-stubs.c" -Destination "$work/package-stubs.c" -Force
    if (!$WithoutPackageResources) {
        python -B "$PSScriptRoot/build-resource.py" "$work/nuget/e_sqlite3.dll" "$work/package-original.res"
        if ($LASTEXITCODE) { throw 'Could not preserve original DLL resources.' }
        $resource = @("$work/package-original.res")
        $link += '/MANIFEST:NO'
    }
    & cl.exe /nologo /LD /MT "/$Optimization" /guard:cf /GS /DNDEBUG @defines @sources @resource @link
    if ($LASTEXITCODE) { throw "SQLite build failed for $variant." }
} finally {
    Pop-Location
}
