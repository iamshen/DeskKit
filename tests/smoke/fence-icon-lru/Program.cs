using DeskKit.Host.Rendering;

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
