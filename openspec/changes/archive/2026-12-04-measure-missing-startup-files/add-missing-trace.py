"""Add a Native AOT-only fixture's catch-site trace to a disposable source worktree."""
from pathlib import Path


def instrument(file, site, entry):
    source = Path(file)
    text = source.read_text(encoding="utf-8")
    assert text.count(entry) == 1, (file, entry)
    suffix = text.index(entry)
    head, tail = text[:suffix], text[suffix:]
    tail = tail.replace(entry, "        long missingStarted = System.Diagnostics.Stopwatch.GetTimestamp();\n" + entry, 1)
    for kind in ("FileNotFoundException", "DirectoryNotFoundException"):
        marker = f"catch ({kind})"
        if marker not in tail:
            continue
        part = tail.index(marker)
        opening = tail.index("{", part + len(marker))
        tail = (tail[:part] + f"catch ({kind} missing)" + tail[part + len(marker):opening + 1] +
                f' DeskKit.Core.StartupFileDiagnostics.Missing("{site}", missingStarted, missing);' + tail[opening + 1:])
    source.write_text(head + tail, encoding="utf-8", newline="\n")


instrument("src/DeskKit.Core/Storage/PathResolver.cs", "portable_marker", """        try
        {
            return (File.GetAttributes(marker)""")
instrument("src/DeskKit.Host/Desktop/IconRecovery.cs", "recovery_snapshot", """        FileStream stream;
        try
        {
            stream = new FileStream(path,""")
instrument("src/DeskKit.Core/Layouts/LayoutStore.cs", "layout", """        try
        {
            return File.ReadAllBytes(layoutPath);""")
instrument("src/DeskKit.Core/Rules/RulesDocument.cs", "rules_document", """        try
        {
            using var file = new FileStream(Path.Combine(directory, "rules.json")""")
instrument("src/DeskKit.Core/Settings/SettingsDocument.cs", "settings", """        string path = Path.Combine(dataDirectory, "settings.json");
        try
        {""")
instrument("src/DeskKit.App/FenceSession.Organize.cs", "fence_classifier", """        string path = Path.Combine(dataDirectory, "rules.json");
        try
        {""")

# SettingsDocument and classifier define their local path before capturing failed file-open duration.
for file, line in (("src/DeskKit.Core/Settings/SettingsDocument.cs", '        string path = Path.Combine(dataDirectory, "settings.json");'),
                   ("src/DeskKit.App/FenceSession.Organize.cs", '        string path = Path.Combine(dataDirectory, "rules.json");')):
    source = Path(file)
    text = source.read_text(encoding="utf-8")
    timestamp = "        long missingStarted = System.Diagnostics.Stopwatch.GetTimestamp();"
    before = timestamp + "\n" + line
    assert text.count(before) == 1
    source.write_text(text.replace(before, line + "\n" + timestamp), encoding="utf-8", newline="\n")

path = Path("src/DeskKit.Core/StartupFileDiagnostics.cs")
assert not path.exists()
path.write_text("""
using System.Diagnostics;

namespace DeskKit.Core;

public static class StartupFileDiagnostics
{
    private static readonly bool Enabled = Environment.GetEnvironmentVariable("DESKKIT_TRACE_STARTUP_MISSING") == "1";

    public static void Missing(string site, long before, Exception error)
    {
        if (!Enabled) return;
        long now = Stopwatch.GetTimestamp();
        string stack = (error.StackTrace ?? "").Replace("\\r", "").Replace("\\n", " ~ ");
        Console.WriteLine($"startup_missing|{now}|{now - before}|{site}|{error.GetType().Name}|{stack}");
    }
}
""".lstrip(), encoding="utf-8", newline="\n")
