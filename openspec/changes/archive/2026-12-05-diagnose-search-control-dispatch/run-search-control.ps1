param(
    [int]$Pairs = 2,
    [switch]$Full,
    [switch]$NoTrace,
    [switch]$FocusWitness,
    [ValidatePattern('^[a-z,-]+$')][string]$Order
)

$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path -LiteralPath 'C:\results' -PathType Container)) {
    throw 'Use an isolated Sandbox account'
}
try {
    if ($Full) {
        $profiles = New-WinUserLanguageList en-US
        $profiles.Add('zh-CN')
        $profiles[1].InputMethodTips.Clear()
        $profiles[1].InputMethodTips.Add('0804:{81D4E9C9-1D3B-41BC-9E6C-4B40BF79E35E}{FA550B04-5AD7-411F-A5AC-CA038EC515D7}')
        Set-WinUserLanguageList $profiles -Force
        Start-Sleep -Seconds 3
    }
    $arguments = "-X utf8 -B C:\fixture\tests\search-control-phases.py --app C:\fixture\app\DeskKit.exe --cli C:\fixture\app\deskkit-cli.exe --output C:\results\samples.jsonl --pairs $Pairs"
    if ($Full) { $arguments += ' --full' }
    if ($NoTrace) { $arguments += ' --no-trace' }
    if ($FocusWitness) { $arguments += ' --focus-witness' }
    if ($Order) { $arguments += (' --variants ' + $Order.Replace(',', ' ')) }
    $options = @{
        FilePath = 'C:\fixture\python\python.exe'
        ArgumentList = $arguments
        WindowStyle = 'Hidden'
        Wait = $true
        PassThru = $true
        RedirectStandardOutput = 'C:\results\stdout.txt'
        RedirectStandardError = 'C:\results\stderr.txt'
    }
    $process = Start-Process @options
    if ($process.ExitCode -ne 0) { throw "Search phase probe returned $($process.ExitCode)." }
    "PASS search phases, full=$Full, trace=$(!$NoTrace)" | Set-Content -LiteralPath 'C:\results\status.txt'
} catch {
    $_ | Out-String | Set-Content -LiteralPath 'C:\results\status.txt'
} finally {
    shutdown.exe /s /t 0
}
