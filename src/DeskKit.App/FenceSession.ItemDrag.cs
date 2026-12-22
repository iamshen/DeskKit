using DeskKit.Core.Layouts;
using DeskKit.Shell.Desktop;

namespace DeskKit.App;

internal sealed partial class FenceSession
{
    private bool DragItem(View source, string path)
    {
        if (source.Placement.ActiveTab is { IsMappedFolder: true })
            return ShellFileDrag.Start(source.Window.Hwnd, path);

        // Register only during our own drag. A foreign MOVE must never cause a source to delete a file.
        List<ShellFileDrop> targets = [];
        View? destination = null;
        bool dropped;
        try
        {
            foreach (var target in views)
            {
                if (target == source || target.Placement.ActiveTab is { IsMappedFolder: true } ||
                    ReferenceEquals(target.Placement, unfiled) || !target.Window.CanAcceptFileDrop)
                    continue;
                var registration = ShellFileDrop.TryRegister(target.Window.Hwnd,
                    candidate => target.Window.CanAcceptFileDrop && StringComparer.OrdinalIgnoreCase.Equals(candidate, path),
                    paths =>
                    {
                        if (paths.Count != 1) return false;
                        destination = target;
                        return true;
                    }, move: true);
                if (registration is not null) targets.Add(registration);
            }
            dropped = ShellFileDrag.Start(source.Window.Hwnd, path);
        }
        finally
        {
            foreach (var registration in targets) registration.Dispose();
        }

        // SHDoDragDrop pumps window messages. Commit only after OLE returns and both views still exist.
        if (dropped && destination is not null && views.Contains(source) && views.Contains(destination))
        {
            string tab = LayoutStore.DesktopTabId(destination.Placement);
            EditLayout(next =>
            {
                next.SetItemOwner(path, categoryIds is null && tab == desktopTab ? null : tab);
                return true;
            }, resetDirectory: destination); // Show the item even if a category filter excluded it.
        }
        return dropped;
    }
}
