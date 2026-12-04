param([string]$Repository = "$PSScriptRoot/../..")

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath $Repository).Path
$box = [IO.Directory]::CreateTempSubdirectory('deskkit-monitor-device-')
$tempRoot = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetFullPath([IO.Path]::GetTempPath()))
if ($box.Parent.FullName -ne $tempRoot -or !$box.Name.StartsWith('deskkit-monitor-device-')) {
    throw "Unexpected smoke directory $($box.FullName)."
}

try {
    $hostProject = [Security.SecurityElement]::Escape((Join-Path $repo 'src/DeskKit.Host/DeskKit.Host.csproj'))
    $appManifest = [Security.SecurityElement]::Escape((Join-Path $repo 'src/DeskKit.App/app.manifest'))
    Copy-Item -LiteralPath (Join-Path $repo 'global.json') -Destination $box.FullName
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net11.0-windows</TargetFramework>
    <OutputType>Exe</OutputType>
    <PublishAot>true</PublishAot>
    <ApplicationManifest>$appManifest</ApplicationManifest>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="$hostProject" />
  </ItemGroup>
</Project>
"@ | Set-Content -LiteralPath (Join-Path $box.FullName 'MonitorSmoke.csproj') -Encoding utf8NoBOM
    @'
using System;
using System.Linq;
using System.Runtime.InteropServices;
using DeskKit.Host.Rendering;

var primary = FenceMonitors.Read().Single(screen => screen.Display.IsPrimary).Display;
nint buffer = Marshal.AllocHGlobal(104); // MONITORINFOEXW contains 40 base bytes and 32 UTF-16 code units.
try
{
    Marshal.WriteInt32(buffer, 104);
    if (!Native.GetMonitorInfoW(Native.MonitorFromPoint(default, 1), buffer))
        return 2;
    string expected = Marshal.PtrToStringUni(buffer + 40)!;
    Console.WriteLine($"primary-device={primary.DeviceId} win32-device={expected}");
    return primary.DeviceId == expected && expected.Length > 1 ? 0 : 3;
}
finally
{
    Marshal.FreeHGlobal(buffer);
}

internal static class Native
{
    [StructLayout(LayoutKind.Sequential)] internal struct Point { public int X, Y; }
    [DllImport("user32.dll", ExactSpelling = true)] internal static extern nint MonitorFromPoint(Point point, uint flags);
    [DllImport("user32.dll", ExactSpelling = true)] internal static extern bool GetMonitorInfoW(nint monitor, nint info);
}
'@ | Set-Content -LiteralPath (Join-Path $box.FullName 'Program.cs') -Encoding utf8NoBOM

    Push-Location -LiteralPath $box.FullName
    try {
        dotnet publish -c Release -r win-x64 -o ./published
        if ($LASTEXITCODE -ne 0) { throw 'Native AOT monitor smoke failed to publish.' }
        ./published/MonitorSmoke.exe
        if ($LASTEXITCODE -ne 0) { throw "Display identity mismatch (exit $LASTEXITCODE)." }
    }
    finally {
        Pop-Location
    }
}
finally {
    Remove-Item -LiteralPath $box.FullName -Recurse -Force
}
