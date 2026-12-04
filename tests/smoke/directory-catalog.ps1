param(
    [string]$Executable = (Join-Path $PSScriptRoot '../../src/DeskKit.Cli/bin/Release/net11.0-windows/win-x64/publish/deskkit-cli.exe')
)

$ErrorActionPreference = 'Stop'
$cli = (Get-Item -LiteralPath $Executable).FullName
$temporary = [IO.Directory]::CreateTempSubdirectory('deskkit-directory-smoke-')
$watch = $null

function Read-Snapshot($line) {
    if (!$line.Wait(5000) -or [string]::IsNullOrEmpty($line.Result)) {
        throw 'The watcher did not write a complete snapshot.'
    }
    $line.Result | ConvertFrom-Json
}

function Assert-Snapshot($snapshot, [string]$type, [string]$sourcePath, [string[]]$names) {
    if ($snapshot.type -ne $type -or $snapshot.source.kind -ne 'Mapped' -or $snapshot.source.path -ne $sourcePath -or
        (@($snapshot.entries.name) -join '|') -cne ($names -join '|')) {
        throw "Unexpected directory snapshot: $($snapshot | ConvertTo-Json -Depth 6 -Compress)"
    }
    foreach ($entry in $snapshot.entries) {
        if ($entry.fullPath -ne (Join-Path $sourcePath $entry.name)) {
            throw "Incorrect entry path for $($entry.name)."
        }
    }
}

try {
    $left = $temporary.CreateSubdirectory('Left source').FullName
    $right = $temporary.CreateSubdirectory('Right source').FullName
    $folder = [IO.Directory]::CreateDirectory((Join-Path $left 'folder'))
    $encodedName = [string][char]0x684C + '.url'
    $hidden = Join-Path $left $encodedName
    [IO.File]::WriteAllText((Join-Path $left 'Z.txt'), 'z')
    [IO.File]::WriteAllText((Join-Path $left 'a.txt'), 'a')
    [IO.File]::WriteAllText((Join-Path $folder.FullName 'nested.txt'), 'nested')
    [IO.File]::WriteAllText($hidden, 'fixture')
    [IO.File]::SetAttributes($hidden, [IO.FileAttributes]::Hidden)

    $listed = & $cli --list-directory (Join-Path $left '.') | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0) { throw 'Native list command failed.' }
    Assert-Snapshot $listed 'snapshot' $left @('a.txt', 'folder', 'Z.txt', $encodedName)
    if (!$listed.entries[1].isDirectory -or $listed.entries[0].isDirectory -or $listed.entries[3].attributes -notmatch 'Hidden') {
        throw 'Native listing did not preserve directory and hidden attributes.'
    }
    'list_exit=0; top_level=True; sorted=True; unicode_and_attributes=True'

    $launch = [Diagnostics.ProcessStartInfo]::new($cli)
    $launch.UseShellExecute = $false
    $launch.CreateNoWindow = $true
    $launch.RedirectStandardOutput = $true
    $launch.StandardOutputEncoding = [Text.Encoding]::UTF8
    $launch.ArgumentList.Add('--watch-directory')
    $launch.ArgumentList.Add($left)
    $launch.ArgumentList.Add($right)
    $launch.ArgumentList.Add((Join-Path $left '.'))
    $watch = [Diagnostics.Process]::Start($launch)

    Assert-Snapshot (Read-Snapshot ($watch.StandardOutput.ReadLineAsync())) 'snapshot' $left @('a.txt', 'folder', 'Z.txt', $encodedName)
    Assert-Snapshot (Read-Snapshot ($watch.StandardOutput.ReadLineAsync())) 'snapshot' $right @()
    $nextLine = $watch.StandardOutput.ReadLineAsync()
    $elapsed = [Diagnostics.Stopwatch]::StartNew()
    [IO.File]::WriteAllText((Join-Path $left 'new.txt'), 'left')
    [IO.File]::AppendAllText((Join-Path $left 'new.txt'), ' append')
    [IO.File]::WriteAllText((Join-Path $right 'incoming.txt'), 'right')
    $first = Read-Snapshot $nextLine
    $milliseconds = $elapsed.ElapsedMilliseconds
    $second = Read-Snapshot ($watch.StandardOutput.ReadLineAsync())
    if ($milliseconds -lt 100 -or $milliseconds -gt 200) {
        throw "The first coalesced update took $milliseconds ms."
    }

    $byRoot = @{}
    foreach ($snapshot in @($first, $second)) { $byRoot[$snapshot.source.path] = $snapshot }
    if ($byRoot.Count -ne 2) { throw 'Expected one coalesced snapshot per changed root.' }
    Assert-Snapshot $byRoot[$left] 'changed' $left @('a.txt', 'folder', 'new.txt', 'Z.txt', $encodedName)
    Assert-Snapshot $byRoot[$right] 'changed' $right @('incoming.txt')

    $nextLine = $watch.StandardOutput.ReadLineAsync()
    if ($nextLine.Wait(300)) { throw 'The burst emitted an extra snapshot or the watcher stopped.' }
    "burst_roots=2; update_ms=$milliseconds; duplicate_root_and_updates=0"

    [IO.File]::Move((Join-Path $left 'new.txt'), (Join-Path $left 'renamed.txt'))
    [IO.File]::Delete((Join-Path $left 'a.txt'))
    Assert-Snapshot (Read-Snapshot $nextLine) 'changed' $left @('folder', 'renamed.txt', 'Z.txt', $encodedName)
    'rename_and_delete=True; unaffected_root_omitted=True'

    $missing = Join-Path $temporary.FullName 'missing'
    $errorOutput = Join-Path $temporary.FullName 'missing.txt'
    $failed = Start-Process -FilePath $cli -ArgumentList @('--list-directory', ('"{0}"' -f $missing)) -RedirectStandardError $errorOutput -WindowStyle Hidden -Wait -PassThru
    if ($failed.ExitCode -ne 2 -or !(Get-Content -LiteralPath $errorOutput -Raw).Contains($missing)) {
        throw 'The unavailable path did not produce an actionable exit.'
    }
    'missing_directory_exit=2'
} finally {
    if ($null -ne $watch) {
        if (!$watch.HasExited) { $watch.Kill(); $watch.WaitForExit() }
        $watch.Dispose()
    }
    $resolved = Get-Item -LiteralPath $temporary.FullName
    $tempRoot = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath([IO.Path]::GetTempPath()))
    if ($resolved.Parent.FullName -eq $tempRoot -and $resolved.Name -like 'deskkit-directory-smoke-*') {
        $resolved.Delete($true)
    }
}
