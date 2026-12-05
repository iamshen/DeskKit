param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[0-9a-fA-F]{64}$')]
    [string]$AppSha256,
    [switch]$FourOnly,
    [switch]$PictureOrigin
)

$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path -LiteralPath 'C:\results' -PathType Container)) {
    throw 'Run as the Windows Sandbox account.'
}

function Run-Probe([string]$Label, [string]$Arguments) {
    $run = Start-Process -FilePath 'C:\python\python.exe' -ArgumentList $Arguments -WindowStyle Hidden -Wait -PassThru `
        -RedirectStandardOutput "C:\results\$Label-stdout.txt" -RedirectStandardError "C:\results\$Label-stderr.txt"
    Add-Content -LiteralPath 'C:\results\status.txt' -Value "$Label exit=$($run.ExitCode)"
}

try {
    $install = Start-Process -FilePath msiexec.exe -ArgumentList '/i C:\fixture\DeskKit-x64.msi /qn /norestart /l*v C:\results\install.log' `
        -WindowStyle Hidden -PassThru -Wait
    if ($install.ExitCode -ne 0) { throw "MSI returned $($install.ExitCode)." }
    'install exit=0' | Set-Content -LiteralPath 'C:\results\status.txt'
    if (!$FourOnly) {
            Run-Probe 'single' '-X utf8 -B C:\fixture\tests\minimal-fence-residency.py --scope installed --default-only --measure-refresh --rounds 2 --output C:\results\single.jsonl'
    }
    if ($PictureOrigin) {
        Run-Probe 'picture-origin' ('-X utf8 -B C:\fixture\tests\installed-picture-origin-pages.py --sha256 {0} --output C:\results\picture-origin.jsonl' -f $AppSha256)
    } else {
        Run-Probe 'four' ('-X utf8 -B C:\fixture\tests\installed-image-pages.py --pairs 2 --sha256 {0} --output C:\results\four.jsonl' -f $AppSha256)
    }
} catch {
    $_ | Out-String | Add-Content -LiteralPath 'C:\results\status.txt'
} finally {
    shutdown.exe /s /t 0
}
