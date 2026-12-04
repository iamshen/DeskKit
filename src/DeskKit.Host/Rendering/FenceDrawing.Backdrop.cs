using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;

namespace DeskKit.Host.Rendering;

internal sealed unsafe partial class FenceDrawing
{
    private FenceBackdrop? backdropSource;
    private ID2D1BitmapBrush* backdropBrush;

    private void DrawBackdrop(D2D1_ROUNDED_RECT outline, FenceBackdrop backdrop, int left, int top, uint dpi)
    {
        if (!ReferenceEquals(backdropSource, backdrop))
            PrepareBackdrop(backdrop);

        float toDip = 96f / dpi;
        D2D_MATRIX_3X2_F transform = default;
        // D2D_MATRIX_3X2_F stores the affine matrix in six row-major floats.
        Span<float> values = new(&transform, 6);
        values[0] = backdrop.Bounds.Width * toDip / backdrop.Width;
        values[3] = backdrop.Bounds.Height * toDip / backdrop.Height;
        values[4] = (backdrop.Bounds.Left - left) * toDip;
        values[5] = (backdrop.Bounds.Top - top) * toDip;
        backdropBrush->SetTransform(&transform);
        target->FillRoundedRectangle(&outline, (ID2D1Brush*)backdropBrush);
    }

    private void PrepareBackdrop(FenceBackdrop backdrop)
    {
        ReleaseBackdrop();
        D2D1_BITMAP_PROPERTIES bitmapProperties = new() { pixelFormat = PixelFormat(), dpiX = 96, dpiY = 96 };
        ID2D1Bitmap* bitmap;
        fixed (byte* pixels = backdrop.Pixels)
        {
            var size = new D2D_SIZE_U { width = (uint)backdrop.Width, height = (uint)backdrop.Height };
            target->CreateBitmap(size, pixels, size.width * 4, &bitmapProperties, &bitmap);
        }
        try
        {
            ID2D1BitmapBrush* prepared;
            target->CreateBitmapBrush(bitmap, null, null, &prepared);
            backdropBrush = prepared;
            backdropSource = backdrop;
        }
        finally { bitmap->Release(); }
    }

    private void ReleaseBackdrop()
    {
        if (backdropBrush != null)
            backdropBrush->Release();
        backdropBrush = null;
        backdropSource = null;
    }
}
