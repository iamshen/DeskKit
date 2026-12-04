param([string]$Cli = "$PSScriptRoot/../../src/DeskKit.Cli/bin/Release/net11.0-windows/win-x64/publish/deskkit-cli.exe")
$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path -LiteralPath $Cli).Path
$work = [IO.Directory]::CreateTempSubdirectory('DeskKit-Classification-')
try {
    $files = New-Item (Join-Path $work.FullName 'files') -ItemType Directory
    $doc = Join-Path $files.FullName '报告.md'
    '测试内容' | Set-Content -LiteralPath $doc -Encoding utf8
    New-Item -ItemType Directory -Path (Join-Path $files.FullName '研发') | Out-Null
    New-Item -ItemType File -Path (Join-Path $files.FullName 'ignored.lnk') | Out-Null
    $digest = (Get-FileHash -LiteralPath $doc).Hash
    $path = Join-Path $work.FullName 'rules.json'
    '{"version":2,"excluded_patterns":["*.lnk"],"rules":[{"id":"report","target_fence_id":"reports","conditions":{"keywords":["报告"]}}]}' |
        Set-Content -LiteralPath $path -Encoding utf8
    $raw = & $exe --preview-classification $files.FullName --rules $path
    if ($LASTEXITCODE) { throw "CLI 退出 $LASTEXITCODE" }
    $result = $raw | ConvertFrom-Json
    if ($result.Count -ne 3 -or ($result | Where-Object name -eq '报告.md').ruleId -ne 'report' -or
        ($result | Where-Object name -eq '研发').targetFenceId -ne 'fence-folders' -or
        !($result | Where-Object name -eq 'ignored.lnk').excluded) { throw '归类结果有误' }
    if ($digest -ne (Get-FileHash -LiteralPath $doc).Hash -or (Get-ChildItem $files).Count -ne 3) {throw '源文件有变'}
    'items=3 matched=report excluded=1 directory=fence-folders sourceIntact=True'
} finally {
    $root = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath([IO.Path]::GetTempPath()))
    if ($work.Parent.FullName -eq $root -and $work.Name -like 'DeskKit-Classification-*') {
        $work.Delete($true)
    }
}
