from pathlib import Path

source = Path("src/DeskKit.App/FenceIconCommand.cs")
before = """                foreach (string path in paths)
                {
                    using var icon = Path.IsPathFullyQualified(path) ? ShellFileIcon.Load(path) : null;"""
after = """                string? mode = Environment.GetEnvironmentVariable("DESKKIT_ICON_TEST_MODE");
                string? marker = Environment.GetEnvironmentVariable("DESKKIT_ICON_TEST_MARKER");
                bool first = false;
                if (mode == "first" && marker is not null)
                {
                    try
                    {
                        using var created = new FileStream(marker, FileMode.CreateNew);
                        first = true;
                    }
                    catch (IOException) when (File.Exists(marker)) { }
                }
                if (mode is not null)
                    Console.Error.WriteLine($"icon_probe {(first || mode == "always" ? "delay" : mode)}");
                if (first || mode == "always")
                    Thread.Sleep(2300);
                foreach (string path in paths)
                {
                    using var icon = mode != "missing" && Path.IsPathFullyQualified(path) ? ShellFileIcon.Load(path) : null;"""
text = source.read_text(encoding="utf-8")
assert text.count(before) == 1
source.write_text(text.replace(before, after), encoding="utf-8")


cache = Path("src/DeskKit.Host/Rendering/FenceIconCache.cs")
text = cache.read_text(encoding="utf-8")
before = '''                if (!hint.Pixels.IsCompleted)
                    return null;'''
after = before + '''
                if (Environment.GetEnvironmentVariable("DESKKIT_ICON_TEST_MODE") is not null)
                    Console.Error.WriteLine("icon_probe_accepted_prefetch");'''
assert text.count(before) == 1
cache.write_text(text.replace(before, after), encoding="utf-8")
