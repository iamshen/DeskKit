using DeskKit.Core.Layouts;
using DeskKit.Host.Rendering;
using DeskKit.Widgets;

namespace DeskKit.App;

internal sealed class NoteSession(string directory, Func<NoteImage?>? previewImage = null, bool desktopHosted = false) : IDisposable
{
    private readonly NoteStore store = new(directory);
    private readonly Dictionary<string, NoteWindow> windows = [];
    private readonly HashSet<string> seen = [];

    internal IEnumerable<nint> WidgetWindows => windows.Values.Select(window => window.WidgetWindow);
    public bool HasDraft => windows.Values.Any(window => window.HasDraft);

    public void Reload(nint owner)
    {
        var incoming = store.List().ToDictionary(note => note.Id);
        var previouslyOpen = windows.Keys.ToHashSet();
        var hidden = windows.Where(pair => pair.Value.HiddenByDesktop).Select(pair => pair.Key).ToHashSet();
        foreach (var (id, window) in windows.ToArray())
            if (!incoming.TryGetValue(id, out var note) || !window.Matches(note))
                window.Dispose();
        foreach (var (id, note) in incoming)
            if (!windows.ContainsKey(id) && (!seen.Contains(id) || previouslyOpen.Contains(id)))
                NoteWindow.Try(owner, () =>
                {
                    Show(note, false);
                    if (hidden.Contains(id)) windows[id].SetDesktopVisible(false);
                });
        seen.IntersectWith(incoming.Keys);
    }

    public void Restore(nint owner)
    {
        if (!File.Exists(Path.Combine(directory, "deskkit.db")))
            return;
        NoteWindow.Try(owner, () =>
        {
            var restored = store.List();
            if (restored.Count == 0) return;
            var monitors = FenceMonitors.Read();
            foreach (var note in restored)
                NoteWindow.Try(owner, () => Show(note, false, monitors));
        });
    }

    public void Create(nint owner) => NoteWindow.Try(owner, () =>
    {
        string id = store.Create("便签", "");
        Open(owner, id);
    });

    public void ShowBin(nint owner) => NoteWindow.Try(owner, () =>
    {
        using var modal = new WidgetLiveSync.ModalEdit();
        var deleted = store.List(deleted: true);
        int selected = NoteRecycleBin.Select(owner, deleted);
        if (selected >= 0 && selected < deleted.Count && store.SetDeleted(deleted[selected].Id, false))
            Open(owner, deleted[selected].Id);
    });

    public void ShowAll(nint owner) => NoteWindow.Try(owner, () =>
    {
        using var modal = new WidgetLiveSync.ModalEdit();
        var active = store.List();
        int selected = NoteRecycleBin.Select(owner, active, deleted: false);
        if (selected >= 0 && selected < active.Count)
            Open(owner, active[selected].Id);
    });

    public void Open(nint owner, string id) => NoteWindow.Try(owner, () =>
    {
        if (windows.TryGetValue(id, out var window))
            window.Show(true);
        else if (store.FindActive(id) is DesktopNote note)
            Show(note, true);
    });

    private void Show(DesktopNote note, bool activate, FenceMonitor[]? monitors = null)
    {
        var monitor = WidgetMonitor.Resolve(monitors ?? FenceMonitors.Read(), note.Bounds.Display);
        double x = note.Bounds.X, y = note.Bounds.Y;
        if (note.Bounds.Display is null && windows.Count != 0)
        {
            x += (windows.Count % 8) * 28;
            y += (windows.Count % 8) * 28;
        }
        var bounds = WidgetMonitor.Place(monitor, new LayoutRect(x, y, note.Bounds.Width, note.Bounds.Height));
        var window = new NoteWindow(note, bounds, directory, store, previewImage, desktopHosted,
            Create, ShowAll, () => windows.Remove(note.Id));
        windows.Add(note.Id, window);
        seen.Add(note.Id);
        if (note.Bounds.Display is null && activate)
            window.SaveBounds();
        window.Show(activate);
    }

    public void SetDesktopVisible(bool show)
    {
        foreach (var note in windows.Values)
            note.SetDesktopVisible(show);
    }

    public void RefreshPinnedMonitors()
    {
        if (!windows.Values.Any(note => note.HasPinnedMonitor))
            return;
        NoteWindow.Try(0, () =>
        {
            var monitors = FenceMonitors.Read();
            foreach (var note in windows.Values)
                note.RestorePinnedMonitor(monitors);
        });
    }

    public void Dispose()
    {
        foreach (var window in windows.Values.ToArray())
            window.Dispose();
    }
}
