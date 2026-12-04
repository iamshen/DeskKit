namespace DeskKit.Host.Rendering;

internal sealed class WidgetRowDrawing : IDisposable
{
    [ThreadStatic] private static FenceDrawing? shared;
    [ThreadStatic] private static int users;
    private bool disposed;

    internal WidgetRowDrawing()
    {
        Drawing = shared ??= new(fenceFormats: false, widgetFormats: true);
        users++;
    }

    internal FenceDrawing Drawing { get; }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        if (--users != 0)
            return;
        shared = null;
        Drawing.Dispose();
    }
}
