param([Parameter(Mandatory)][string]$Tag)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

. "$PSScriptRoot/chocolatey-status.ps1"

function ConvertTo-DeskKitPackageVersion([string]$ReleaseTag) {
    if ($ReleaseTag -match '^v(\d+\.\d+\.\d+)$') { return $Matches[1] }
    if ($ReleaseTag -notmatch '^v(\d+\.\d+\.\d+)-beta\.([1-9]\d?)$') { throw "Invalid tag: $ReleaseTag" }
    return "$($Matches[1])-beta$($Matches[2].PadLeft(2, '0'))"
}

# The public version list omits submissions under review. Query exact versions, including across tag gaps.
$target = ConvertTo-DeskKitPackageVersion $Tag
$current = Get-DeskKitPackageStatus $target
if ($current -in 'Submitted', 'Approved', 'Exempted') {
    Write-Host "DeskKit $target already exists ($current). Skipping duplicate push."
    return $false
}
if ($current -ne 'Missing') { throw "Check existing DeskKit $target status: $current" }

# Git's version:refname can put beta tags ahead of the corresponding final release.
# Sort the original SemVer tags before converting beta.8 to Chocolatey's beta08.
$tags = git tag --list 'v*.*.*'
$candidates = $tags |
    Where-Object { $_ -ne $Tag -and $_ -cmatch '^v\d+\.\d+\.\d+(-beta\.[1-9]\d?)?$' } |
    Sort-Object { [semver]$_.Substring(1) } -Descending
foreach ($candidate in $candidates) {
    $version = ConvertTo-DeskKitPackageVersion $candidate
    $status = Get-DeskKitPackageStatus $version
    if ($status -eq 'Missing') { continue }
    while ($status -eq 'Submitted') {
        Write-Host "DeskKit $version is still in moderation. Checking again in 120 seconds."
        Start-Sleep -Seconds 120
        $status = Get-DeskKitPackageStatus $version
    }
    if ($status -notin 'Approved', 'Exempted') { throw "Check DeskKit $version status: $status" }
    Write-Host "DeskKit $version is $status."
    break
}
return $true
