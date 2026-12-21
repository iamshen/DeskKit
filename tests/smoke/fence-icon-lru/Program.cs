using DeskKit.Host.Rendering;
using DeskKit.App;

var items = Enumerable.Range(0, 24).Select(i => new FenceItem($"{i}", $"{i}", 0, 0, default)).ToArray();
int requests = 0;
int size = 16;
FenceIconCache cache = Create();

FenceIconCache Create() => new(paths =>
{
    requests += paths.Length;
    return Task.FromResult<IReadOnlyDictionary<string, FenceIconPixels?>>(paths.ToDictionary(
        p => p, p => size == 0 ? null : new FenceIconPixels((uint)size, (uint)size, new byte[size * size * 4])));
});

void Show(int index, bool hit = false)
{
    int before = requests;
    cache.Use(items, index, index + 1);
    cache.Complete(true);
    if (requests - before != (hit ? 0 : 1) || cache.Visible.Count != 1 || !cache.Visible.ContainsKey(items[index]))
        throw new Exception($"Unexpected lookup for {index}, expected hit={hit}");
}

for (int i = 0; i <= 16; i++) Show(i);
Show(0, true);
Show(17);
Show(0, true);
Show(1); // The oldest entry was evicted, not the recently restored one.
cache.InvalidateRecent();
Show(0);
Show(1); // Do not retain a departure across a snapshot change.
Show(0, true);
items[1] = items[1] with { Length = 100 };
Show(1);

cache = Create();
size = 64;
for (int i = 0; i <= 5; i++) Show(i);
Show(1, true);
Show(0); // Byte limit is four 64x64 icons.
foreach (int dimension in new[] { 0, 256 })
{
    cache = Create();
    size = dimension;
    Show(0);
    Show(1);
    Show(0);
}
Console.WriteLine("PASS count, promotion, eviction, bytes, oversized, null, identity and snapshot invalidation");

using var stream = new MemoryStream();
using var writer = new BinaryWriter(stream);
void Row(uint width, uint height, byte[] bgra)
{
    writer.Write(width);
    writer.Write(height);
    writer.Write(bgra);
}
byte[] pixels = [0, 0, 0, 255, 5, 6, 7, 255];
Row(1, 2, pixels);
Row(1, 2, pixels);
Row(0, 0, []);
Row(2, 1, pixels);
Row(2, 1, [0, 0, 0, 255, 5, 6, 8, 255]);
string[] paths = ["a", "b", "c", "d", "e"];
stream.Position = 0;
var icons = FenceIconCommand.ReadResponse(stream, paths);
if (icons.Count != paths.Length || !ReferenceEquals(icons["a"], icons["b"]) ||
    icons["c"] != null || icons["d"]!.Width != 2 || icons["e"]!.Bgra[6] != 8 ||
    !icons["a"]!.Bgra.SequenceEqual(pixels))
    throw new InvalidDataException("Different icons were merged or identical icons were duplicated.");
stream.SetLength(stream.Length - 1);
stream.Position = 0;
try { FenceIconCommand.ReadResponse(stream, paths); throw new Exception("Truncated pixels accepted"); }
catch (EndOfStreamException) { }
stream.SetLength(0);
Row(257, 2, []);
stream.Position = 0;
try { FenceIconCommand.ReadResponse(stream, ["a"]); throw new Exception("Invalid width accepted"); }
catch (InvalidDataException) { }
Console.WriteLine("PASS shared pixels, dimensions, distinct glyphs, null and malformed icon replies");
