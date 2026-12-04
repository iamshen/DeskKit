using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal sealed record NoteImage(Stream Stream, string Extension, Action? Release = null) : IDisposable
{
    public void Dispose()
    {
        try { Stream.Dispose(); }
        finally { Release?.Invoke(); }
    }
}

internal static unsafe class NoteClipboard
{
    private static readonly uint Png = RegisterClipboardFormatW("PNG");

    internal static NoteImage ReadFixture(string path)
    {
        FileStream source = File.OpenRead(path);
        try
        {
            bool png = Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase);
            Span<byte> bytes = stackalloc byte[40];
            int length = source.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
            source.Position = 0;
            return Wrap(source, bytes[..length], checked((uint)source.Length), png) ?? throw new InvalidDataException("测试图片格式无效。");
        }
        catch
        {
            source.Dispose();
            throw;
        }
    }

    public static NoteImage? Read(nint owner)
    {
        if (!OpenClipboard(owner))
            return null;
        try
        {
            var image = (Png == 0 ? null : ReadFormat(Png, true)) ?? ReadFormat(17, false) ?? ReadFormat(8, false);
            if (image is not null)
                return image;
        }
        catch
        {
            CloseClipboard();
            throw;
        }
        CloseClipboard();
        return null;
    }

    private static NoteImage? ReadFormat(uint format, bool png)
    {
        nint memory = GetClipboardData(format);
        if (memory == 0)
            return null;
        nuint length = GlobalSize(memory);
        if (length is < 8 or > (256 * 1024 * 1024))
            return null;
        byte* data = (byte*)GlobalLock(memory);
        if (data == null)
            return null;
        bool retained = false;
        try
        {
            ReadOnlySpan<byte> bytes = new(data, (int)length);
            var source = new UnmanagedMemoryStream(data, (long)length);
            NoteImage? image = Wrap(source, bytes, (uint)length, png, () =>
            {
                GlobalUnlock(memory);
                CloseClipboard();
            });
            retained = image is not null;
            if (!retained)
                source.Dispose();
            return image;
        }
        finally
        {
            if (!retained)
                GlobalUnlock(memory);
        }
    }

    private static NoteImage? Wrap(Stream stream, ReadOnlySpan<byte> data, uint length, bool png, Action? release = null)
    {
        if (png)
            return data.Length >= 8 && BinaryPrimitives.ReadUInt64BigEndian(data) == 0x89504E470D0A1A0A
                ? new(stream, ".png", release) : null;
        byte[]? header = BitmapFileHeader(data, length);
        return header is null ? null : new(new PrefixedBitmap(header, stream), ".bmp", release);
    }

    private static byte[]? BitmapFileHeader(ReadOnlySpan<byte> dib, uint length)
    {
        if (dib.Length < 40)
            return null;
        uint size = BinaryPrimitives.ReadUInt32LittleEndian(dib);
        ushort depth = BinaryPrimitives.ReadUInt16LittleEndian(dib[14..]);
        uint compression = BinaryPrimitives.ReadUInt32LittleEndian(dib[16..]);
        uint colors = BinaryPrimitives.ReadUInt32LittleEndian(dib[32..]);
        if (size is not (40 or 52 or 56 or 108 or 124) || depth is not (1 or 4 or 8 or 16 or 24 or 32))
            return null;
        if (depth <= 8 && colors == 0)
            colors = 1u << depth;
        ulong offset = size + (colors * 4ul) + (size == 40 ? compression switch { 3 => 12u, 6 => 16u, _ => 0u } : 0u);
        if (offset >= length)
            return null;
        byte[] header = new byte[14];
        header[0] = (byte)'B';
        header[1] = (byte)'M';
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(2), length + 14);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(10), (uint)offset + 14);
        return header;
    }

    private sealed class PrefixedBitmap(byte[] header, Stream source) : Stream
    {
        private int index;
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));
        public override int Read(Span<byte> buffer)
        {
            int count = Math.Min(buffer.Length, header.Length - index);
            header.AsSpan(index, count).CopyTo(buffer);
            index += count;
            return count + source.Read(buffer[count..]);
        }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing)
        {
            if (disposing)
                source.Dispose();
            base.Dispose(disposing);
        }
    }

    [DllImport("user32")] private static extern bool OpenClipboard(nint owner);
    [DllImport("user32")] private static extern bool CloseClipboard();
    [DllImport("user32")] private static extern nint GetClipboardData(uint format);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern uint RegisterClipboardFormatW(string format);
    [DllImport("kernel32")] private static extern nuint GlobalSize(nint memory);
    [DllImport("kernel32")] private static extern nint GlobalLock(nint memory);
    [DllImport("kernel32")] private static extern bool GlobalUnlock(nint memory);
}
