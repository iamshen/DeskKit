"""Check the real module snapshot against libraries loaded only by a temporary test process."""
import os
from pathlib import Path
import subprocess
import tempfile

root = Path(__file__).resolve().parents[2]
compiler = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
with tempfile.TemporaryDirectory() as temp:
    work = Path(temp)
    for i, company in enumerate(("Other", "Stardock Corporation")):
        folder = work / str(i)
        folder.mkdir()
        source = folder / "fixture.cs"
        source.write_text(f'[assembly:System.Reflection.AssemblyCompany("{company}")] public class Fixture {{}}', encoding="utf8")
        subprocess.run([compiler, "/nologo", "/target:library", "/platform:x64", "/out:" + str(folder / "DesktopDock64.dll"), source], check=True)
    host = root / "src/DeskKit.Host/DeskKit.Host.csproj"
    (work / "probe.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0-windows</TargetFramework><OutputType>Exe</OutputType><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Include="Program.cs"/><ProjectReference Include="{host}"/></ItemGroup></Project>""", encoding="utf8")
    (work / "Program.cs").write_text("""
using System;
using System.Reflection;
using System.Runtime.InteropServices;
using DeskKit.Host.Desktop;
var probe = typeof(ConflictDetector).GetMethod("FindFencesModule", BindingFlags.Static | BindingFlags.NonPublic)!;
bool Match() => probe.Invoke(null, new object[] { Environment.ProcessId }) is bool found ? found : throw new Exception("snapshot failed");
if (Match()) return 1;
for (int i = 0; i < args.Length; i++)
{
    var module = NativeLibrary.Load(args[i]);
    try { if (Match() != (i == 1)) return 2; }
    finally { NativeLibrary.Free(module); }
}
return Match() ? 3 : 0;
""", encoding="utf8")
    subprocess.run(["dotnet", "run", "--project", work / "probe.csproj", "-c", "Release", "--",
                    work / "0/DesktopDock64.dll", work / "1/DesktopDock64.dll"], cwd=root, check=True)
print("Live private-process snapshot: absent, unrelated vendor, Stardock metadata and unloaded library passed")
