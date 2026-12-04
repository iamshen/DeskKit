using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;

[GeneratedComInterface]
[Guid("00000121-0000-0000-C000-000000000046")]
internal partial interface IDropSource
{
    [PreserveSig] int QueryContinueDrag(int escapePressed, uint keyState);
    [PreserveSig] int GiveFeedback(uint effect);
}

[GeneratedComClass]
internal partial class CancelSource : IDropSource
{
    public int QueryContinueDrag(int escapePressed, uint keyState) => 0x40101; // DRAGDROP_S_CANCEL
    public int GiveFeedback(uint effect) => 0x40102; // DRAGDROP_S_USEDEFAULTCURSORS

    internal static unsafe void Verify(nint data)
    {
        var source = ComInterfaceMarshaller<IDropSource>.ConvertToUnmanaged(new CancelSource());
        try
        {
            uint thread = GetCurrentThreadId();
            using var wake = new Timer(_ => PostThreadMessageW(thread, 0x0200, 0, 0), null, 50, 50);
            int result = SHDoDragDrop(0, data, (nint)source, 1, out uint effect);
            Console.WriteLine($"cancelHResult=0x{result:X} effect={effect}");
            if (result != 0x40101 || effect != 0)
                throw new InvalidOperationException("The Shell did not cancel the OLE drag.");
        }
        finally { ComInterfaceMarshaller<IDropSource>.Free(source); }
    }

    [DllImport("kernel32")] private static extern uint GetCurrentThreadId();
    [DllImport("user32")] private static extern bool PostThreadMessageW(uint thread, uint message, nint wParam, nint lParam);
    [DllImport("shell32", ExactSpelling = true)]
    private static extern int SHDoDragDrop(nint owner, nint data, nint source, uint allowed, out uint effect);
}
