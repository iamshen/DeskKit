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
