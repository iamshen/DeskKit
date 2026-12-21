param([Parameter(Mandatory)][string]$Results)

# Check the 96-DPI guest screenshots, independently of the list selection API.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
foreach ($mode in 'installed','portable') {
    $top = $null
    $index = 0
    foreach ($page in 'general','organize','search','about') {
        $image = [Drawing.Bitmap]::FromFile((Join-Path $Results "fresh-$mode/$page.png"))
        try {
            $rows = @(0..244 | Where-Object { $image.GetPixel(139,$_).Name -eq 'ffe8ebef' })
            if ($rows.Count -ne 32 -or $rows[-1] - $rows[0] -ne 31) {
                throw "$mode/$page expected one 32px selection band"
            }
            if ($index -eq 0) { $top = $rows[0] }
            if ($rows[0] -ne $top + $index * 36) { throw "$mode/$page unexpected selection position" }
            "$mode $page #E8EBEF y=$($rows[0])..$($rows[-1])"
            $index++
        } finally {
            $image.Dispose()
        }
    }
}
