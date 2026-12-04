using DeskKit.Search;

var desktop = new[]
{
    Environment.GetFolderPath(Environment.SpecialFolder.Programs, Environment.SpecialFolderOption.DoNotVerify),
    Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolderOption.DoNotVerify)
};

string fixture = Directory.CreateTempSubdirectory("DeskKit-app-shortcuts-").FullName;
string previous = Environment.CurrentDirectory;
try
{
    Environment.CurrentDirectory = fixture;
    foreach (var folder in new[] { "personal", "common" })
    {
        string group = Path.Combine(folder, "Named");
        Directory.CreateDirectory(group);
        File.WriteAllText(Path.Combine(group, folder == "personal" ? "Shared.LNK" : "shared.lnk"), "");
        File.WriteAllText(Path.Combine(group, folder + ".appref-ms"), "");
        for (int i = 0; i < 128; ++i)
        {
            File.WriteAllText(Path.Combine(group, folder + i + ".lnk"), "");
            File.WriteAllText(Path.Combine(group, folder + i + ".txt"), "");
        }
    }

    string[] isolated = ["personal", "common"];
    Check(isolated);
    Check([Path.Combine(fixture, "personal") + Path.DirectorySeparatorChar, Path.Combine(fixture, "common")]);
    Check(desktop);
    var cancellation = new CancellationTokenSource();
    using (var iterator = ApplicationShortcuts.Read(isolated, cancellation.Token).GetEnumerator())
    {
        if (!iterator.MoveNext()) throw new Exception("Empty cancellation fixture");
        cancellation.Cancel();
        try
        {
            iterator.MoveNext();
            throw new Exception("Enumerator ignored cancellation");
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
    }
    cancellation.Dispose();
    foreach (var (scenario, roots) in new[] { ("known_folders", desktop), ("isolated", isolated) })
    {
        for (int iteration = 1; iteration <= 4; ++iteration)
        {
            if (iteration % 2 != 0)
            {
                Measure(OriginalShortcuts.Read, roots, scenario, iteration, "baseline");
                Measure(ApplicationShortcuts.Read, roots, scenario, iteration, "candidate");
            }
            else
            {
                Measure(ApplicationShortcuts.Read, roots, scenario, iteration, "candidate");
                Measure(OriginalShortcuts.Read, roots, scenario, iteration, "baseline");
            }
        }
    }
    Console.WriteLine("PASS ordered equality, personal duplicate precedence, relative/absolute paths, ignored extensions, mid-enumeration cancellation");
}
finally
{
    Environment.CurrentDirectory = previous;
    Directory.Delete(fixture, recursive: true);
}

static void Check(string[] roots)
{
    var expected = OriginalShortcuts.Read(roots, default).ToArray();
    var actual = ApplicationShortcuts.Read(roots, default).ToArray();
    if (!actual.SequenceEqual(expected))
        throw new InvalidOperationException($"Shortcut enumeration differs: {actual.Length} vs {expected.Length}");
}

static void Measure(Func<IEnumerable<string>, CancellationToken, IEnumerable<SearchDocument>> read,
    string[] roots, string scenario, int iteration, string variant)
{
    var hash = new HashCode();
    int count = 0;
    long before = GC.GetAllocatedBytesForCurrentThread();
    foreach (var document in read(roots, default))
    {
        hash.Add(document);
        ++count;
    }
    long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
    Console.WriteLine($"{{\"scenario\":\"{scenario}\",\"pair\":{iteration},\"variant\":\"{variant}\",\"items\":{count},\"bytes\":{allocated},\"checksum\":{hash.ToHashCode()}}}");
}

namespace DeskKit.Search
{
    public enum SearchCategory { All, Notes, Todos, Files, Applications, Recent }
    public readonly record struct SearchDocument(SearchCategory Category, string Id, string Title, string Body);
}
