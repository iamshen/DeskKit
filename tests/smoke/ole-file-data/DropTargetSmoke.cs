using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using DeskKit.Shell.Desktop;

internal static partial class DropTargetSmoke
{
    private const uint CopyEffect = 1;
    private const uint MoveEffect = 2;
    private const uint LeftButton = 1;
    private const uint Shift = 4;
    private const uint Control = 8;

    internal static int Verify()
    {
        var sandbox = Directory.CreateTempSubdirectory("DeskKit Ole 文件-");
        try
        {
            string source = sandbox.CreateSubdirectory("来源").FullName;
            string root = sandbox.CreateSubdirectory("映射").FullName;
            string child = Directory.CreateDirectory(Path.Combine(root, "子目录")).FullName;
            string? current = root;

            nint window = CreateWindowExW(0x80, "STATIC", "DeskKit OLE drop probe", 0x80000000,
                120, 80, 320, 240, 0, 0, 0, 0);
            if (window == 0)
                throw new Win32Exception();
            try
            {
                string photo = MakeFile(source, "附件图片.png");
                List<string> attachments = [];
                using (var receiver = ShellFileDrop.TryRegister(window, p => Path.GetExtension(p) == ".png",
                    paths => { attachments.AddRange(paths); return true; }))
                {
                    using var photoTarget = new NativeContract(receiver ?? throw new InvalidOperationException("Missing photo receiver"));
                    UsingFile(photo, data =>
                    {
                        uint effect = CopyEffect | MoveEffect;
                        photoTarget.DragEnter(data, LeftButton, default, ref effect);
                        Require(effect == CopyEffect, "Image drag offered only copy");
                        photoTarget.Drop(data, 0, default, ref effect);
                        Require(effect == CopyEffect && attachments.SequenceEqual([photo]) && File.Exists(photo), "Image copied");
                    });
                    UsingFile(MakeFile(source, "排除.txt"), data =>
                    {
                        uint effect = CopyEffect;
                        photoTarget.DragEnter(data, LeftButton, default, ref effect);
                        Require(effect == 0, "Unsupported file rejected");
                    });
                }
                Console.WriteLine("Native CF_HDROP image, copy and unsupported file passed");
                var drop = ShellFolderDrop.TryRegister(window, () => current) ??
                    throw new InvalidOperationException("Windows did not register the native target.");
                using (drop)
                {
                    using var duplicate = ShellFolderDrop.TryRegister(window, () => current);
                    Require(duplicate is null, "OLE rejected a duplicate registration");

                    using var handler = new NativeContract(drop);
                    string copied = MakeFile(source, "复制到子目录.txt");
                    current = child;
                    UsingFile(copied, data =>
                    {
                        uint effect = CopyEffect | MoveEffect;
                        Require(handler.DragEnter(data, LeftButton | Control, default, ref effect) == 0 && effect == CopyEffect,
                            $"Shell accepted a copy to the current child directory (effect {effect})");
                        effect = CopyEffect | MoveEffect;
                        Require(handler.Drop(data, Control, default, ref effect) == 0 && effect == CopyEffect, "Shell completed a copy");
                    });
                    string copyDestination = Path.Combine(child, Path.GetFileName(copied));
                    WaitForFile(copyDestination);
                    Require(File.ReadAllText(copyDestination) == File.ReadAllText(copied), "Copy preserved both contents");

                    string moved = MakeFile(source, "移入映射根目录.txt");
                    current = root;
                    UsingFile(moved, data =>
                    {
                        uint effect = CopyEffect | MoveEffect;
                        Require(handler.DragEnter(data, LeftButton | Shift, default, ref effect) == 0 && effect == MoveEffect,
                            "Shell accepted an explicit move to the root");
                        effect = CopyEffect | MoveEffect;
                        int outcome = handler.Drop(data, Shift, default, ref effect);
                        Console.WriteLine($"Shell move hresult=0x{outcome:X8} effect={effect}");
                        Require(outcome == 0, "Shell completed a move");
                    });
                    WaitForFile(Path.Combine(root, Path.GetFileName(moved)));
                    Require(!File.Exists(moved), "Explicit move removed only the temporary source");

                    string cancelled = MakeFile(source, "离开和切换.txt");
                    UsingFile(cancelled, data =>
                    {
                        uint effect = CopyEffect;
                        Require(handler.DragEnter(data, LeftButton | Control, default, ref effect) == 0 && effect == CopyEffect,
                            "Shell accepted the original directory");
                        Require(handler.DragLeave() == 0, "DragLeave cancelled the target");
                        effect = CopyEffect;
                        Require(handler.Drop(data, Control, default, ref effect) == 0 && effect == 0, "Drop after leaving was rejected");

                        effect = CopyEffect;
                        Require(handler.DragEnter(data, LeftButton | Control, default, ref effect) == 0 && effect == CopyEffect,
                            "Repeated drag entered normally");
                        current = child;
                        effect = CopyEffect;
                        Require(handler.Drop(data, Control, default, ref effect) == 0 && effect == 0, "Navigation rejected a stale target");

                        current = null;
                        effect = CopyEffect;
                        Require(handler.DragEnter(data, LeftButton | Control, default, ref effect) == 0 && effect == 0,
                            "Collapsed or unavailable view rejected the drag");
                    });
                    Require(File.Exists(cancelled) && !File.Exists(Path.Combine(root, Path.GetFileName(cancelled))) &&
                        !File.Exists(Path.Combine(child, Path.GetFileName(cancelled))), "Cancellation left all files untouched");
                }

                using var rebound = ShellFolderDrop.TryRegister(window, () => root);
                Require(rebound is not null, "Revoking released the native window registration");
            }
            finally { DestroyWindow(window); }
        }
        finally { sandbox.Delete(recursive: true); }

        Console.WriteLine("OLE register/revoke, Shell Ctrl-copy to child, Shift-move to root, cancel and stale/hidden targets passed.");
        return 0;
    }

    private sealed unsafe class NativeContract : IDisposable
    {
        private readonly nint contract;

        internal NativeContract(IFolderDropTarget target)
        {
            nint unknown = DropRegistration.CreateTarget(target);
            try
            {
                var id = new Guid("00000122-0000-0000-C000-000000000046");
                Marshal.ThrowExceptionForHR(Marshal.QueryInterface(unknown, id, out contract));
                var unknownId = new Guid("00000000-0000-0000-C000-000000000046");
                Marshal.ThrowExceptionForHR(Marshal.QueryInterface(contract, unknownId, out nint identity));
                try { Require(unknown == identity, "COM identity returned the original IUnknown"); }
                finally { Marshal.Release(identity); }
                var unsupported = new Guid("00000003-0000-0000-C000-000000000046");
                Require(Marshal.QueryInterface(contract, unsupported, out nint none) == unchecked((int)0x80004002) && none == 0,
                    "Unsupported COM interface returned E_NOINTERFACE");
            }
            finally { Marshal.Release(unknown); }
        }

        private nint* Table => *(nint**)contract;

        internal int DragEnter(nint data, uint keys, DropPoint point, ref uint effect)
        {
            var enter = (delegate* unmanaged[Stdcall]<nint, nint, uint, DropPoint, uint*, int>)Table[3];
            fixed (uint* result = &effect)
                return enter(contract, data, keys, point, result);
        }

        internal int DragLeave() => ((delegate* unmanaged[Stdcall]<nint, int>)Table[5])(contract);

        internal int Drop(nint data, uint keys, DropPoint point, ref uint effect)
        {
            var drop = (delegate* unmanaged[Stdcall]<nint, nint, uint, DropPoint, uint*, int>)Table[6];
            fixed (uint* result = &effect)
                return drop(contract, data, keys, point, result);
        }

        public void Dispose() => Marshal.Release(contract);
    }

    private static string MakeFile(string directory, string name)
    {
        string path = Path.Combine(directory, name);
        File.WriteAllText(path, "DeskKit OLE 临时样本");
        return path;
    }

    private static void UsingFile(string path, Action<nint> action)
    {
        nint data = ShellFileDrag.CreateFileDataObject(path);
        try { action(data); }
        finally { Marshal.Release(data); }
    }

    private static void WaitForFile(string path)
    {
        var time = Stopwatch.StartNew();
        while (!File.Exists(path) && time.Elapsed < TimeSpan.FromSeconds(5))
        {
            while (PeekMessageW(out Message message, 0, 0, 0, 1))
            {
                TranslateMessage(ref message);
                DispatchMessageW(ref message);
            }
            Thread.Sleep(20);
        }
        Require(File.Exists(path), "Shell created the destination file");
    }

    private static void Require(bool result, string name)
    {
        if (!result)
            throw new InvalidOperationException(name);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Message
    {
        public nint Window;
        public uint Id;
        public nuint Param;
        public nint Value;
        public uint Time;
        public DropPoint Point;
        public uint Private;
    }

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16, SetLastError = true)]
    private static partial nint CreateWindowExW(uint extended, string name, string title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint module, nint param);
    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(nint window);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool PeekMessageW(out Message message, nint window, uint first, uint last, uint remove);
    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref Message message);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint DispatchMessageW(ref Message message);
}
