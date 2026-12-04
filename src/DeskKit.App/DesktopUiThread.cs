using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DeskKit.App;

internal static unsafe class DesktopUiThread
{
    private sealed class Invocation(Func<int> main)
    {
        public Func<int> Main { get; } = main;
        public int ExitCode { get; set; }
        public ExceptionDispatchInfo? Error { get; set; }
    }

    public static int Run(Func<int> main)
    {
        var invocation = new Invocation(main);
        var argument = GCHandle.Alloc(invocation);
        // NativeAOT's managed entry thread already has a COM apartment. Create a native
        // thread so modal Shell and WIC calls can enter and release STA where they are used.
        using var thread = CreateThread(0, 0, &Callback, GCHandle.ToIntPtr(argument), 0, 0);
        if (thread.IsInvalid)
        {
            var error = new Win32Exception();
            argument.Free();
            throw error;
        }

        if (WaitForSingleObject(thread, uint.MaxValue) != 0)
            throw new Win32Exception();

        invocation.Error?.Throw();
        return invocation.ExitCode;
    }
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static uint Callback(nint argument)
    {
        var handle = GCHandle.FromIntPtr(argument);
        var invocation = (Invocation)handle.Target!;
        handle.Free();
        try { invocation.ExitCode = invocation.Main(); }
        catch (Exception error) { invocation.Error = ExceptionDispatchInfo.Capture(error); }
        return 0;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeWaitHandle CreateThread(nint attributes, nuint stackSize,
        delegate* unmanaged[Stdcall]<nint, uint> callback, nint argument, uint flags, nint threadId);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(SafeWaitHandle thread, uint milliseconds);
}
