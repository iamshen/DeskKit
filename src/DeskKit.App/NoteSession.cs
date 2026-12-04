using System.Drawing;
using DeskKit.Core.Layouts;
using DeskKit.Host.Rendering;
using DeskKit.Widgets;

namespace DeskKit.App;

internal sealed class NoteSession(string directory, Func<NoteImage?>? previewImage = null, bool desktopHosted = false) : IDisposable
{
    private readonly NoteStore store = new(directory);
    private readonly Dictionary<string, NoteWindow> windows = [];

    public void Restore(nint owner)
    {
        if (!File.Exists(Path.Combine(directory, "deskkit.db")))
            return;
        NoteWindow.Try(owner, () =>
        {
            foreach (var note in store.List())
                NoteWindow.Try(owner, () => Show(note, false));
        });
    }

    public void Create(nint owner) => NoteWindow.Try(owner, () =>
    {
        string id = store.Create("便签", "");
        Open(owner, id);
    });

    public void ShowBin(nint owner) => NoteWindow.Try(owner, () =>
    {
        var deleted = store.List(deleted: true);
        int selected = NoteRecycleBin.Select(owner, deleted);
        if (selected >= 0 && selected < deleted.Count && store.SetDeleted(deleted[selected].Id, false))
            Open(owner, deleted[selected].Id);
    });

    public void Open(nint owner, string id) => NoteWindow.Try(owner, () =>
    {
        if (windows.TryGetValue(id, out var window))
            window.Show(true);
        else if (store.List().FirstOrDefault(note => note.Id == id) is DesktopNote note)
            Show(note, true);
    });

    private void Show(DesktopNote note, bool activate)
    {
        FenceMonitor[] monitors = FenceMonitors.Read();
        if (monitors.Length == 0)
            throw new InvalidOperationException("找不到可显示便签的显示器。");
        FenceMonitor monitor = monitors.FirstOrDefault(current =>
            string.Equals(current.Display.DeviceId, note.Bounds.Display, StringComparison.OrdinalIgnoreCase));
        if (monitor.Display is null)
            monitor = monitors.FirstOrDefault(current => current.Display.IsPrimary, monitors[0]);
        var work = monitor.Display.WorkArea;
        double width = Math.Min(Math.Max(note.Bounds.Width, 1), work.Width);
        double height = Math.Min(Math.Max(note.Bounds.Height, 1), work.Height);
        double x = note.Bounds.X, y = note.Bounds.Y;
        if (note.Bounds.Display is null && windows.Count != 0)
        {
            x += (windows.Count % 8) * 28;
            y += (windows.Count % 8) * 28;
        }
        var logical = new LayoutRect(Math.Clamp(x, work.X, work.X + work.Width - width),
            Math.Clamp(y, work.Y, work.Y + work.Height - height), width, height);
        (int left, int top) = monitor.ToScreen(logical);
        var bounds = new Rectangle(left, top, (int)Math.Round(width * monitor.Display.DpiScale),
            (int)Math.Round(height * monitor.Display.DpiScale));
        var window = new NoteWindow(note, bounds, directory, store, previewImage, desktopHosted, () => windows.Remove(note.Id));
        windows.Add(note.Id, window);
        if (note.Bounds.Display is null && activate)
            window.SaveBounds();
        window.Show(activate);
    }

    public void Dispose()
    {
        foreach (var window in windows.Values.ToArray())
            window.Dispose();
    }
}
