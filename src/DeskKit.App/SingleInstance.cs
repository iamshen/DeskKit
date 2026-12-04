using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DeskKit.App;

internal sealed partial class SingleInstance : IDisposable
{
    private const string MutexName = @"Global\DeskKit_SingleInstance";
    private const int ErrorAccessDenied = 5;
    private const int ErrorAlreadyExists = 183;

    private readonly SafeWaitHandle mutex;

    private SingleInstance(SafeWaitHandle mutex)
    {
        this.mutex = mutex;
    }

    public static SingleInstance? TryAcquire()
    {
        SafeWaitHandle mutex = CreateMutex(0, true, MutexName);
        int error = Marshal.GetLastPInvokeError();
        if (error == ErrorAlreadyExists || (mutex.IsInvalid && error == ErrorAccessDenied))
        {
            mutex.Dispose();
            return null;
        }

        if (mutex.IsInvalid)
        {
            mutex.Dispose();
            throw new Win32Exception(error);
        }

        return new SingleInstance(mutex);
    }

    public void Dispose()
    {
        ReleaseMutex(mutex);
        mutex.Dispose();
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateMutexW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    private static partial SafeWaitHandle CreateMutex(nint attributes, [MarshalAs(UnmanagedType.Bool)] bool initialOwner, string name);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReleaseMutex(SafeWaitHandle mutex);
}
