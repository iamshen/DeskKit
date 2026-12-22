# Offline fixture. Only the read-only moderation gate runs, never choco push.
$ErrorActionPreference = 'Stop'
$target = 'v1.0.23-beta.1'
function git { $target; 'v1.0.22-beta.10'; 'v1.0.22-beta.9' }
function Start-Sleep([int]$Seconds) { $delays.Add($Seconds) }
function Invoke-WebRequest($Uri, [switch]$SkipHttpErrorCheck, $TimeoutSec) {
    if (!$responses.Count) { throw 'Unexpected request' }
    $version = ($Uri -split "Version='")[1].TrimEnd("')")
    $queries.Add($version)
    $state = $responses.Dequeue()
    switch ($state) {
        'Missing' { return @{StatusCode=404; Content='<error xmlns="http://schemas.microsoft.com/ado/2007/08/dataservices/metadata"/>'} }
        'Offline' { throw 'Simulated outage' }
        'Invalid' { return @{StatusCode=200; Content='<html/>'} }
        default {
            $xml = "<entry><title type='text'>deskkit</title><properties><Version>$version</Version><PackageStatus>$state</PackageStatus></properties></entry>"
            return @{StatusCode=200; Content=$xml}
        }
    }
}

function Test-ModerationGate([string[]]$States, $Expected, [string]$Waits = '') {
    $responses = [Collections.Generic.Queue[string]]::new($States)
    $queries = [Collections.Generic.List[string]]::new()
    $delays = [Collections.Generic.List[int]]::new()
    try {
        $result = & "$PSScriptRoot/../../scripts/wait-chocolatey.ps1" -Tag $target
    } catch {
        if ($null -ne $Expected) { throw }
        $result = $null
    }
    if ($responses.Count -or $result -ne $Expected -or ($delays -join ',') -ne $Waits) {
        throw "Failed $States, result=$result, waits=$delays"
    }
    return $queries -join ','
}

$path = Test-ModerationGate Missing,Missing,Submitted,Submitted,Exempted $true '120,120'
if ($path -ne '1.0.23-beta01,1.0.22-beta10,1.0.22-beta09,1.0.22-beta09,1.0.22-beta09') { throw $path }
Test-ModerationGate Missing,Approved $true
Test-ModerationGate Missing,Missing,Missing $true
Test-ModerationGate Submitted $false
Test-ModerationGate Exempted $false
Test-ModerationGate Missing,Offline,Approved $true '30'
Test-ModerationGate Missing,Invalid,Invalid,Invalid $null '30,30'
Test-ModerationGate Missing,Submitted,Missing $null '120'
Test-ModerationGate Missing,Rejected $null
Write-Host 'PASS: Chocolatey moderation gate'
