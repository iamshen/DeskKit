param(
    [string]$Fixture = 'C:\fixture',
    [string]$Results = 'C:\results',
    [switch]$KeepGuest
)
$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path -LiteralPath $Results -PathType Container)) {
    throw 'Use the isolated Sandbox account and an existing result directory.'
}
$cert = $null
try {
    $cert = New-SelfSignedCertificate -Type Custom -Subject 'CN=DeskKit Primary Menu Sandbox Probe' -KeyUsage DigitalSignature -CertStoreLocation 'Cert:\CurrentUser\My' -TextExtension @('2.5.29.37={text}1.3.6.1.5.5.7.3.3')
    Export-Certificate -Cert $cert -FilePath (Join-Path $Results 'DeskKit-menu-test.cer') | Out-Null
    Import-Certificate -FilePath (Join-Path $Results 'DeskKit-menu-test.cer') -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople' | Out-Null
    foreach ($name in @('DeskKit.PrimaryMenu.msix','DeskKit.PrimaryMenu.Upgrade.msix')) {
        if (!(Test-Path -LiteralPath (Join-Path $Fixture $name))) {
            if ($name -eq 'DeskKit.PrimaryMenu.msix') { throw "Required input $name missing" }
            continue
        }
        $signed = Join-Path $Results $name
        Copy-Item -LiteralPath (Join-Path $Fixture $name) -Destination $signed
        & "$Fixture\signtool.exe" sign /fd SHA256 /sha1 $cert.Thumbprint $signed | Out-File "$Results\identity-sign.txt" -Append
        if ($LASTEXITCODE -ne 0) { throw "SignTool failed for $name with $LASTEXITCODE" }
        & "$Fixture\signtool.exe" verify /pa $signed | Out-File "$Results\identity-sign.txt" -Append
        if ($LASTEXITCODE -ne 0) { throw "Signature verification failed for $name with $LASTEXITCODE" }
        Get-FileHash -Algorithm SHA256 -LiteralPath $signed | Format-List | Out-String | Out-File "$Results\identity-sign.txt" -Append
    }
    'PASS signed and verified only in the isolated guest; public certificate exported' | Out-File "$Results\identity-sign.txt" -Append
} catch {
    $_ | Out-String | Out-File "$Results\identity-sign.txt" -Append
    throw
} finally {
    if ($cert) {
        Remove-Item -LiteralPath "Cert:\LocalMachine\TrustedPeople\$($cert.Thumbprint)" -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath "Cert:\CurrentUser\My\$($cert.Thumbprint)" -ErrorAction SilentlyContinue
    }
    if (!$KeepGuest) { shutdown.exe /s /t 0 }
}
