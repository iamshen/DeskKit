"""Link the product reader into an AOT process whose child closes stdin or stalls."""
import argparse
from importlib import import_module
import json
from pathlib import Path
import subprocess
import tempfile
from xml.sax.saxutils import escape

pipe_probe = import_module("recent-pipes").pipe_probe
source_path = "src/DeskKit.App/RecentShellCommand.cs"

program = r'''using DeskKit.App;
if (args is [RecentShellCommand.Switch])
{
    if (Environment.GetEnvironmentVariable("DESKKIT_TEST_WRITE_STALL") == "1")
        Thread.Sleep(1500);
    return 7;
}

bool cancel = args is ["cancel"];
Environment.SetEnvironmentVariable("DESKKIT_TEST_WRITE_STALL", cancel ? "1" : null);
DirectoryInfo root = Directory.CreateTempSubdirectory("DeskKit-Recent-write-");
if (!Path.GetFullPath(root.FullName).StartsWith(
    Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())) + Path.DirectorySeparatorChar,
    StringComparison.OrdinalIgnoreCase))
    throw new IOException("Temporary directory boundary failed.");
try
{
    string longPath = root.FullName;
    for (int i = 0; i < 100; i++)
        longPath = Path.Combine(longPath, new string('x', 116));
    Directory.CreateDirectory(longPath);
    if (!Directory.Exists(longPath)) throw new IOException("Long directory absent.");
    Console.WriteLine($"START {longPath.Length}");
    _ = Console.ReadLine();
    for (int i = 0; i < 4; i++)
    {
        using var stop = new CancellationTokenSource();
        if (cancel)
            stop.CancelAfter(250);
        try
        {
            if ((await RecentShellCommand.ReadAsync(longPath, stop.Token)).Length != 0 || cancel)
                return 1;
        }
        catch (OperationCanceledException) when (cancel && stop.IsCancellationRequested)
        {
            Console.WriteLine("EXPECTED CANCEL");
        }
        Console.WriteLine($"DONE {i}");
        _ = Console.ReadLine();
    }
    return 0;
}
finally
{
    root.Delete(true);
}
'''


def instrument(source):
    for line in ("            input.Close();", "            child.StandardInput.Close();"):
        if line in source:
            source = source.replace(line, '            Console.WriteLine("WRITTEN");\n' + line, 1)
    body = "        {\n            token.ThrowIfCancellationRequested();\n            return [];\n        }"
    assert body in source and 'Console.WriteLine("WRITTEN")' in source
    return source.replace(body, body.replace("            return [];",
                                             '            Console.WriteLine("FAIL " + error.GetType().Name);\n            return [];'))


def build(folder, source):
    src = escape(Path("src").resolve().as_posix(), {'"': "&quot;"})
    folder.mkdir()
    project = folder / "WriteFailure.csproj"
    project.write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net11.0-windows</TargetFramework><OutputType>Exe</OutputType>
    <PublishAot>true</PublishAot><ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
  </PropertyGroup>
  <ItemGroup>
    <ProjectReference Include="{src}/DeskKit.Shell/DeskKit.Shell.csproj" />
    <ProjectReference Include="{src}/DeskKit.Search/DeskKit.Search.csproj" />
    <Compile Include="{src}/DeskKit.App/RecentDocumentHistory.cs" Link="RecentDocumentHistory.cs" />
  </ItemGroup>
</Project>""", encoding="utf-8")
    (folder / "Program.cs").write_text(program, encoding="utf-8")
    (folder / "RecentShellCommand.cs").write_text(instrument(source), encoding="utf-8")
    output = folder / "out"
    subprocess.run(["dotnet", "publish", project, "-c", "Release", "-r", "win-x64", "-o", output], check=True)
    return output / "WriteFailure.exe"


def exercise(app, mode, snapshot):
    command = [app, "cancel"] if mode == "cancel" else [app]
    with subprocess.Popen(command, stdin=subprocess.PIPE, stdout=subprocess.PIPE, text=True, encoding="utf-8") as process:
        try:
            begin = process.stdout.readline().strip()
            assert begin.startswith("START "), begin
            initial = snapshot(int(process._handle), None)["pipes"]
            for cycle in range(4):
                process.stdin.write("\n")
                process.stdin.flush()
                markers = []
                while True:
                    line = process.stdout.readline().strip()
                    assert line, (process.poll(), markers)
                    if line.startswith("DONE "):
                        break
                    markers.append(line)
                assert markers == (["EXPECTED CANCEL"] if mode == "cancel" else ["FAIL IOException"]), markers
                pipes = snapshot(int(process._handle), None)["pipes"]
                yield dict(mode=mode, iteration=cycle + 1, initial=initial, pipes=pipes, lines=markers)
            process.stdin.write("\n")
            process.stdin.flush()
            assert process.wait(5) == 0
        finally:
            if process.poll() is None:
                process.kill()
                process.wait()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--baseline", default="7623fd1")
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    baseline = subprocess.check_output(["git", "show", f"{args.baseline}:{source_path}"], encoding="utf-8")
    sources = {"baseline": baseline, "candidate": Path(source_path).read_text(encoding="utf-8")}
    snapshot = pipe_probe()
    with tempfile.TemporaryDirectory(prefix="DeskKit-recent-write-probe-") as tmp, args.out.open("x", encoding="utf-8") as stream:
        for variant, source in sources.items():
            app = build(Path(tmp) / variant, source)
            for mode in ("early-exit", "cancel"):
                records = list(exercise(app, mode, snapshot))
                counts = [len(record["pipes"]) for record in records]
                differences = [new - old for old, new in zip(counts, counts[1:])]
                expected = 1 if variant == "baseline" else 0
                assert differences == [expected] * 3, (variant, mode, counts)
                for record in records:
                    print(json.dumps(dict(variant=variant, **record)), file=stream, flush=True)
                print(variant, mode, counts, flush=True)


if __name__ == "__main__":
    main()
