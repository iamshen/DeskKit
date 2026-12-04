using System.Runtime.InteropServices;
using Windows.Win32.Graphics.Imaging;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DeskKit.Host.Rendering;

public sealed record FenceIconPixels(uint Width, uint Height, byte[] Bgra)
{
    public const uint MaximumDimension = 256;

    public static int ByteCount(uint width, uint height) =>
        width is > 0 and <= MaximumDimension && height is > 0 and <= MaximumDimension
            ? (int)(width * height * 4)
            : 0;
}

// This object lives in the icon-extraction process. WIC and Explorer icon handlers retire with it.
public sealed unsafe class FenceIconDecoder : IDisposable
{
    private static readonly Guid WicClass = new("cacaf262-9370-4615-a13b-9f5539da4c0a");
    private static readonly Guid WicFactory = new("ec5ec8a9-c395-4314-9c77-54d7a935ff70");
    private static readonly Guid PremultipliedBgra = new("6fddc324-4e03-4bfe-b185-3d77768dc910");
    private bool uninitializeOle;
    private IWICImagingFactory* imaging;

    public FenceIconDecoder()
    {
        uninitializeOle = OleInitialize(0) >= 0;
        try
        {
            Guid clsid = WicClass;
            Guid iid = WicFactory;
            Marshal.ThrowExceptionForHR(CoCreateInstance(&clsid, 0, 1, &iid, out nint factory));
            imaging = (IWICImagingFactory*)factory;
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public FenceIconPixels? Read(SafeHandle icon)
    {
        if (icon.IsInvalid)
            return null;
        IWICBitmap* bitmap = null;
        IWICFormatConverter* converter = null;
        try
        {
            imaging->CreateBitmapFromHICON(new HICON(icon.DangerousGetHandle()), &bitmap);
            imaging->CreateFormatConverter(&converter);
            Guid format = PremultipliedBgra;
            converter->Initialize((IWICBitmapSource*)bitmap, &format, 0, null, 0, 0);
            uint width, height;
            converter->GetSize(&width, &height);
            int length = FenceIconPixels.ByteCount(width, height);
            if (length == 0)
                return null;
            byte[] pixels = new byte[length];
            fixed (byte* data = pixels)
                converter->CopyPixels(null, width * 4, (uint)length, data);
            return new(width, height, pixels);
        }
        catch (COMException)
        {
            return null;
        }
        finally
        {
            if (converter != null) converter->Release();
            if (bitmap != null) bitmap->Release();
        }
    }

    public void Dispose()
    {
        if (imaging != null) imaging->Release();
        imaging = null;
        if (uninitializeOle)
        {
            uninitializeOle = false;
            OleUninitialize();
        }
    }

    [DllImport("ole32")] private static extern int CoCreateInstance(Guid* clsid, nint outer, uint context, Guid* iid, out nint instance);
    [DllImport("ole32")] private static extern int OleInitialize(nint reserved);
    [DllImport("ole32")] private static extern void OleUninitialize();
}
