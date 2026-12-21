using System.Runtime.InteropServices;

namespace DeskKit.App;

internal static unsafe class IdleMemory
{
    [StructLayout(LayoutKind.Sequential)]
    private struct HeapOptimizeInfo
    {
        internal uint Version;
        internal uint Flags;
    }

    [DllImport("kernel32", ExactSpelling = true)]
    private static extern nint GetProcessHeap();

    [DllImport("kernel32", ExactSpelling = true)]
    private static extern int HeapSetInformation(nint heap, int kind, HeapOptimizeInfo* info, nuint size);

    public static void OptimizeDefaultHeap() => Optimize(GetProcessHeap());

    public static void OptimizeNativeHeaps() => Optimize(0);

    public static void ReleaseTransientResources()
    {
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true);
        OptimizeNativeHeaps();
    }

    private static void Optimize(nint heap)
    {
        const int HeapOptimizeResources = 3;
        var info = new HeapOptimizeInfo { Version = 1 };
        _ = HeapSetInformation(heap, HeapOptimizeResources, &info, (nuint)sizeof(HeapOptimizeInfo));
    }
}
