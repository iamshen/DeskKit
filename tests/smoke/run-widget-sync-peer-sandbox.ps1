param([string]$InputRoot = 'C:\fixture', [string]$Control = 'C:\control')

$ErrorActionPreference = 'Stop'
if ($env:USERNAME -ne 'WDAGUtilityAccount' -or !(Test-Path -LiteralPath $Control -PathType Container)) {
    throw 'Run this script inside a fresh Windows Sandbox.'
}

try {
    $route = Get-NetRoute -AddressFamily IPv4 -DestinationPrefix '0.0.0.0/0' |
        Where-Object NextHop -ne '0.0.0.0' | Sort-Object RouteMetric | Select-Object -First 1
    $ipv4 = Get-NetIPAddress -InterfaceIndex $route.InterfaceIndex -AddressFamily IPv4 |
        Where-Object AddressState -eq 'Preferred' | Select-Object -First 1
    if (!$ipv4 -or !$route.NextHop) { throw 'Sandbox did not receive a private TCP path.' }

    $executable = 'C:\DeskKitSyncthingTest.exe'
    Copy-Item -LiteralPath (Join-Path $InputRoot 'syncthing.exe') -Destination $executable
    $firewall = netsh.exe advfirewall firewall add rule 'name=DeskKit isolated Syncthing test' dir=in action=allow `
        protocol=TCP "localip=$($ipv4.IPAddress)" localport=43121 "remoteip=$($route.NextHop)" "program=$executable"
    $firewall | Set-Content -LiteralPath (Join-Path $Control 'guest-firewall.txt')
    $probe = Join-Path $InputRoot 'tests\widget-sync-two-peers.py'
    $bundle = Join-Path $InputRoot 'DeskKit-portable.zip'
    $launch = '-X utf8 -B "{0}" guest --provider "{1}" --bundle "{2}" --workspace C:\DeskKitSyncPeer --control "{3}" --listen-ip {4}' -f `
        $probe, $executable, $bundle, $Control, $ipv4.IPAddress
    $proc = Start-Process -FilePath (Join-Path $InputRoot 'python\python.exe') -ArgumentList $launch `
        -RedirectStandardOutput (Join-Path $Control 'guest-out.txt') -RedirectStandardError (Join-Path $Control 'guest-err.txt') `
        -WindowStyle Hidden -Wait -PassThru
    if ($proc.ExitCode -ne 0) { throw "Guest probe returned $($proc.ExitCode)." }
    'PASS guest received, published and applied after reconnect' | Set-Content -LiteralPath (Join-Path $Control 'guest-status.txt')
} catch {
    $_ | Out-String | Set-Content -LiteralPath (Join-Path $Control 'guest-status.txt')
} finally {
    shutdown.exe /s /t 0
}
