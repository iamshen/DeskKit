param([Parameter(Mandatory)][string]$Tag)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

function Get-DeskKitPackageStatus([string]$Version) {
    $url = "https://community.chocolatey.org/api/v2/Packages(Id='deskkit',Version='$Version')"
    for ($attempt = 1; $attempt -le 3; $attempt++) {
        try {
            $response = Invoke-WebRequest $url -SkipHttpErrorCheck -TimeoutSec 30
            [xml]$body = $response.Content
            if ($response.StatusCode -eq 404 -and $body.error.NamespaceURI -eq 'http://schemas.microsoft.com/ado/2007/08/dataservices/metadata') {
                return 'Missing'
            }
            $package = $body.entry.properties
            if ($response.StatusCode -ne 200 -or $body.entry.title.InnerText -ne 'deskkit' -or
                $package.Version -ne $Version -or !$package.PackageStatus) {
                throw "Unexpected Chocolatey response for $Version (HTTP $($response.StatusCode))"
            }
            return $package.PackageStatus
        } catch {
            if ($attempt -eq 3) { throw }
            Write-Warning "Chocolatey lookup failed for $Version, retrying in 30 seconds. $_"
            Start-Sleep -Seconds 30
        }
    }
}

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
