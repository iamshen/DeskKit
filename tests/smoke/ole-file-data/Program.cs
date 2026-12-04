using System.Diagnostics;
using System.Runtime.InteropServices;
using DeskKit.Shell.Desktop;

internal static unsafe class Program
{
    private static readonly Guid DataObject = new("0000010e-0000-0000-c000-000000000046");

    [STAThread]
    private static int Main(string[] args)
    {
        Marshal.ThrowExceptionForHR(OleInitialize(0));
        try
        {
            return args switch
            {
                ["read", var packet, var expected] => Receive(packet, expected),
                ["--drop-target"] => DropTargetSmoke.Verify(),
                _ => Send()
            };
        }
        finally { OleUninitialize(); }
    }

    private static int Send()
    {
        var box = Directory.CreateTempSubdirectory("DeskKit-ole-");
        try
        {
            string file = Path.Combine(box.FullName, "临时 文件.txt");
            string packet = Path.Combine(box.FullName, "data.objref");
            File.WriteAllText(file, "DeskKit 临时样本");
            nint data = ShellFileDrag.CreateFileDataObject(file);
            try
            {
                CancelSource.Verify(data);
                Marshal.ThrowExceptionForHR(SHCreateStreamOnFileEx(packet, 0x1012, 0, true, 0, out var stream));
                try
                {
                    Marshal.ThrowExceptionForHR(CoMarshalInterface(stream, DataObject, data, 0, 0, 0));
                }
                finally { Marshal.Release(stream); }
                var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false };
                start.ArgumentList.Add("read");
                start.ArgumentList.Add(packet);
                start.ArgumentList.Add(file);
                using var receiver = Process.Start(start)!;
                nint child = receiver.Handle;
                Marshal.ThrowExceptionForHR(CoWaitForMultipleHandles(0x18, 10000, 1, &child, out _));
                receiver.WaitForExit();
                return receiver.ExitCode == 0 && File.ReadAllText(file) == "DeskKit 临时样本" ? 0 : 1;
            }
            finally { Marshal.Release(data); }
        }
        finally { box.Delete(true); }
    }

    private static int Receive(string packet, string expected)
    {
        Marshal.ThrowExceptionForHR(SHCreateStreamOnFileEx(packet, 0x20, 0, false, 0, out var stream));
        try
        {
            Marshal.ThrowExceptionForHR(CoUnmarshalInterface(stream, DataObject, out var data));
            try
            {
                var format = new System.Runtime.InteropServices.ComTypes.FORMATETC
                {
                    cfFormat = 15, dwAspect = System.Runtime.InteropServices.ComTypes.DVASPECT.DVASPECT_CONTENT,
                    lindex = -1, tymed = System.Runtime.InteropServices.ComTypes.TYMED.TYMED_HGLOBAL
                };
                var getData = (delegate* unmanaged[Stdcall]<nint,System.Runtime.InteropServices.ComTypes.FORMATETC*,Medium*,int>)(*(nint**)data)[3];
                Medium medium;
                Marshal.ThrowExceptionForHR(getData(data, &format, &medium));
                try
                {
                    uint length = DragQueryFileW(medium.Handle, 0, null, 0);
                    var buffer = new char[length + 1];
                    fixed (char* path = buffer)
                    {
                        uint count = DragQueryFileW(medium.Handle, 0xffffffff, null, 0);
                        uint read = DragQueryFileW(medium.Handle, 0, path, length + 1);
                        bool valid = count == 1 && new string(path, 0, (int)read) == expected;
                        Console.WriteLine($"receiverPid={Environment.ProcessId} CF_HDROP={count} fullPathMatches={valid}");
                        return valid ? 0 : 2;
                    }
                }
                finally { ReleaseStgMedium(&medium); }
            }
            finally { Marshal.Release(data); }
        }
        finally { Marshal.Release(stream); }
    }

    [StructLayout(LayoutKind.Sequential)] private struct Medium { public uint Type; public nint Handle, Release; }
    [DllImport("ole32")] private static extern int OleInitialize(nint reserved);
    [DllImport("ole32")] private static extern void OleUninitialize();
    [DllImport("ole32")] private static extern int CoMarshalInterface(nint stream, in Guid iid, nint data, uint context, nint reserved, uint flags);
    [DllImport("ole32")] private static extern int CoUnmarshalInterface(nint stream, in Guid iid, out nint data);
    [DllImport("ole32")] private static extern int CoWaitForMultipleHandles(uint flags, uint timeout, uint count, nint* handles, out uint index);
    [DllImport("ole32")] private static extern void ReleaseStgMedium(Medium* medium);
    [DllImport("shlwapi", CharSet=CharSet.Unicode, ExactSpelling=true)] private static extern int SHCreateStreamOnFileEx(string path,uint mode,uint attributes,bool create,nint template,out nint stream);
    [DllImport("shell32", ExactSpelling=true)] private static extern uint DragQueryFileW(nint drop,uint index,char* path,uint capacity);
}
