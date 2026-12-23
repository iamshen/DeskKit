using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using DeskKit.Core.Desktop;
using DeskKit.Core.Layouts;
using DeskKit.Host.Rendering;
using DeskKit.Shell.Desktop;

namespace DeskKit.App;

internal sealed partial class FenceSession
{
    public void NewFence(nint owner) => RunCommand(owner, () => CreateFence("新建格子", null));

    public void MapFolder(nint owner) => RunCommand(owner, () =>
    {
        string? initial = preview ? Path.GetDirectoryName(dataDirectory) : null;
        if (PickMappedDirectory(owner, initial, "映射文件夹") is { } path)
            CreateFence(DirectoryLabel(path), path);
    });

    private string? PickMappedDirectory(nint owner, string? initial, string title)
    {
        if (FolderPicker.Pick(owner, initial, title) is not { } selected)
            return null;
        string path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(selected));
        ReadItems([new DirectorySource(DirectorySourceKind.Mapped, path)], tolerateUnavailable: false);
        return path;
    }

    private void CreateFence(string title, string? mappedDirectory)
    {
        FenceMonitor[] monitors = FenceMonitors.Read();
        if (monitors.Length == 0)
            throw new InvalidOperationException("未找到可放置格子的屏幕。");

        LayoutDisplay display = monitors.FirstOrDefault(monitor => monitor.Display.IsPrimary, monitors[0]).Display;
        LayoutRect work = display.WorkArea;
        EditLayout(next =>
        {
            var obstacles = WidgetBounds(monitors.First(m => m.Display == display)).ToList();
            if (next.SnapshotCount == 0 && !preview)
                next.AddInitialDesktopFence(display, views.FirstOrDefault(v => v.Placement.Id == InitialDesktopId)?.Placement.Bounds ??
                    FencePlacementPolicy.Find(work, obstacles), "桌面");

            obstacles.AddRange(next.Resolve(monitors.Select(m => m.Display).ToArray())
                .Where(item => item.Display == display).Select(item => item.Fence.IsCollapsed
                    ? item.Fence.Bounds with { Height = Math.Min(32, item.Fence.Bounds.Height) } : item.Fence.Bounds));
            var bounds = FencePlacementPolicy.Find(work, obstacles);
            if (mappedDirectory is null) next.AddEmptyFence(display, bounds, title);
            else next.AddFence(display, bounds, title, mappedDirectory);
            return true;
        });
    }

    private void OpenItem(View view, string path) => RunCommand(view.Window.Hwnd, () =>
    {
        if (view.MappedRoot is not null && Directory.Exists(path))
        {
            ChangeDirectory(view, path);
        }
        else
        {
            using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
    });

    private void Back(View view) => RunCommand(view.Window.Hwnd, () =>
    {
        if (view.CanGoBack && Path.GetDirectoryName(view.Sources[0].Path) is { } parent)
            ChangeDirectory(view, parent);
    });

    private void ChangeDirectory(View view, string path)
    {
        DirectorySource[] sources = [new(DirectorySourceKind.Mapped, path)];
        FenceItem[] items = ReadItems(sources, tolerateUnavailable: false, placement: view.Placement);
        StopWatching();
        try
        {
            view.Sources = sources;
            view.Window.ShowDirectory(view.PresentationTitle, items);
        }
        finally
        {
            StartWatching();
        }
    }

    private void HandleFenceMenuCommand(View view, uint command)
    {
        if (Enum.IsDefined((FenceViewOption)command))
        {
            RunCommand(view.Window.Hwnd, () => EditLayout(next =>
            {
                return next.SetViewOption(EnsureStoredFence(next, view), (FenceViewOption)command);
            }));
        }
        else if (command >= FenceMenu.FirstPaletteCommand && command - FenceMenu.FirstPaletteCommand < FenceMenu.Palettes.Length)
            RunCommand(view.Window.Hwnd, () => EditLayout(next => next.SetFencePalette(EnsureStoredFence(next, view),
                FenceMenu.Palettes[command - FenceMenu.FirstPaletteCommand].Key)));
        else if ((FenceMenuCommand)command == FenceMenuCommand.EditOpacity)
            RunCommand(view.Window.Hwnd, () =>
            {
                double effective = Appearance(layout.Theme, view.Placement).BodyOpacity;
                if (FenceOpacityDialog.Show(view.Window.Hwnd, effective, out double? value))
                    EditLayout(next => next.SetFenceOpacity(EnsureStoredFence(next, view), value));
            });
        else if ((FenceMenuCommand)command == FenceMenuCommand.Search && view.MappedRoot is not null)
            RunCommand(view.Window.Hwnd, () =>
            {
                if (FenceRenameDialog.Show(view.Window.Hwnd, view.Window.SearchFilter, search: true) is { } query)
                    view.Window.SetSearchFilter(query);
            });
        else if ((FenceMenuCommand)command == FenceMenuCommand.Back)
            Back(view);
        else if ((FenceMenuCommand)command == FenceMenuCommand.Dissolve)
            RunCommand(view.Window.Hwnd, () =>
            {
                if (!FenceMenu.ConfirmDissolve(view.Window.Hwnd, view.Placement.Title)) return;
                EditLayout(next =>
                {
                    if (!next.RemoveFence(EnsureStoredFence(next, view))) return false;
                    bool releasesDesktop = view.Placement.Tabs.Count == 0 || view.Placement.Tabs.Any(tab => !tab.IsMappedFolder);
                    if (releasesDesktop)
                    {
                        var remaining = next.Resolve(FenceMonitors.Read().Select(screen => screen.Display).ToArray());
                        if (remaining.Count != 0 && LayoutStore.DefaultDesktopTab(remaining.Select(item => item.Fence)) is null &&
                            !remaining.Any(item => item.Fence.Tabs.Any(tab => LayoutStore.CategoryOf(tab) is not null)))
                            next.AddFence(view.Display, view.Placement.Bounds, "桌面");
                    }
                    return true;
                });
            });
        else if ((FenceMenuCommand)command == FenceMenuCommand.Rename)
            RunCommand(view.Window.Hwnd, () =>
            {
                string? title = FenceRenameDialog.Show(view.Window.Hwnd, view.Placement.Title);
                if (title is not null && title != view.Placement.Title)
                    EditLayout(next => next.RenameFence(EnsureStoredFence(next, view), title));
            });
        else if ((FenceMenuCommand)command == FenceMenuCommand.OpenMappedRoot && view.MappedRoot is { } root)
            RunCommand(view.Window.Hwnd, () =>
            {
                if (!Directory.Exists(root)) throw new DirectoryNotFoundException("原映射文件夹不存在或无法访问。");
                SearchPathActions.Open(root);
            });
        else if ((FenceMenuCommand)command == FenceMenuCommand.NewTab)
            RunCommand(view.Window.Hwnd, () => AddMappedTab(view));
        else if ((FenceMenuCommand)command == FenceMenuCommand.Retarget && view.Placement.ActiveTab is { IsMappedFolder: true } mapped)
            RunCommand(view.Window.Hwnd, () =>
            {
                string? current = view.Sources.FirstOrDefault()?.Path;
                if (PickMappedDirectory(view.Window.Hwnd, Directory.Exists(current) ? current : null, "更改映射路径") is { } path)
                    EditLayout(next => next.RetargetMappedTab(view.Placement.Id, mapped.Id, path), view);
            });
        else if ((FenceMenuCommand)command == FenceMenuCommand.Unmap && view.MappedRoot is not null)
            RunCommand(view.Window.Hwnd, () =>
            {
                if (view.Placement.ActiveTab is { IsMappedFolder: true } tab && FenceMenu.ConfirmUnmap(view.Window.Hwnd))
                    EditLayout(next => next.RemoveMappedTab(view.Placement.Id, tab.Id));
            });
        else if ((FenceMenuCommand)command == FenceMenuCommand.LockPosition)
            RunCommand(view.Window.Hwnd, () => EditLayout(next =>
                next.SetFenceLocked(view.StoredDisplay, EnsureStoredFence(next, view), !view.Window.IsLocked)));
        else if ((FenceMenuCommand)command is >= FenceMenuCommand.ToggleCollapse and <= FenceMenuCommand.RollupDelay1000)
            HandleRollupCommand(view, (FenceMenuCommand)command);
    }

    private void HandleRollupCommand(View view, FenceMenuCommand command, bool restoreCollapseFocus = false) =>
        RunCommand(view.Window.Hwnd, () =>
        {
            string id = view.Placement.Id;
            bool changed = EditLayout(next =>
            {
                id = EnsureStoredFence(next, view);
                LayoutDisplay display = view.StoredDisplay;
                return command switch
                {
                    FenceMenuCommand.ToggleCollapse => next.SetFenceRollup(display, id, collapsed: !view.Placement.IsCollapsed),
                    FenceMenuCommand.ToggleAutoCollapse => next.SetFenceRollup(display, id, autoCollapse: !view.Placement.AutoCollapse),
                    FenceMenuCommand.ToggleEdgeAutoHide => next.SetFenceRollup(display, id, edgeAutoHide: !view.Placement.EdgeAutoHide),
                    FenceMenuCommand.RollupDelay250 => next.SetFenceRollup(display, id, collapseDelayMs: 250),
                    FenceMenuCommand.RollupDelay500 => next.SetFenceRollup(display, id, collapseDelayMs: 500),
                    FenceMenuCommand.RollupDelay1000 => next.SetFenceRollup(display, id, collapseDelayMs: 1000),
                    _ => false
                };
            });
            if (changed && restoreCollapseFocus)
                views.FirstOrDefault(next => next.Display.DeviceId == view.Display.DeviceId && next.Placement.Id == id)
                    ?.Window.FocusCollapseAction();
        });

    private bool SaveBounds(View view, Rectangle physicalBounds)
    {
        bool saved = false;
        RunCommand(view.Window.Hwnd, () =>
        {
            var monitors = FenceMonitors.Read();
            if (monitors.Length == 0)
                throw new InvalidOperationException("未找到格子所在的屏幕。");

            var target = FenceMonitors.FindForBounds(monitors, physicalBounds);
            LayoutRect bounds = target.ToLogical(physicalBounds);
            if (target.Display == projectedDisplay)
            {
                double origin = target.Display.WorkArea.X;
                bounds = bounds with
                {
                    X = origin + (bounds.X - origin) / projectionScale,
                    Width = bounds.Width / projectionScale
                };
            }
            if (view.Placement.IsCollapsed)
                bounds = bounds with { Height = view.Placement.Bounds.Height };

            saved = EditLayout(next => next.PlaceFence(view.StoredDisplay, target.Display, EnsureStoredFence(next, view), bounds));
        });
        return saved;
    }

    private string EnsureStoredFence(LayoutStore next, View view) =>
        next.SnapshotCount == 0 && !preview && view.Placement.Id == InitialDesktopId
            ? next.AddInitialDesktopFence(view.Display, view.Placement.Bounds, view.Placement.Title).Id
            : view.Placement.Id;

    private void SaveManualFileOrder(View view, IReadOnlyList<string> order) => RunCommand(view.Window.Hwnd, () =>
    {
        var next = LayoutStore.Load(dataDirectory);
        if (!next.SetManualFileOrder(view.Placement.Id, view.Placement.ActiveTab?.Id, view.Sources.Select(source => source.Path), order))
            return;
        next.Save();

        StopWatching();
        try
        {
            layout = next;
            foreach (View current in views.Where(candidate => candidate.Placement.Id == view.Placement.Id))
            {
                var updated = next.Resolve([current.Display]).FirstOrDefault(candidate => candidate.Fence.Id == current.Placement.Id);
                if (updated is null) continue;
                current.Placement = updated.Fence;
                current.Window.QueueItems(ReadViewItems(current.Sources, current.Placement));
            }
        }
        finally { StartWatching(); }
    });

    private bool EditLayout(Func<LayoutStore, bool> edit, View? resetDirectory = null)
    {
        var next = LayoutStore.Load(dataDirectory);
        if (!edit(next))
            return false;

        next.Save();
        ReloadViews(next, resetDirectory);
        return true;
    }

    private static LayoutRect DefaultBounds(LayoutRect work) => FencePlacementPolicy.Find(work, []);

    private static string DirectoryLabel(string path)
    {
        string name = Path.GetFileName(path);
        return name.Length == 0 ? path : name;
    }

    private string? RenameItem(string path, string name)
    {
        try
        {
            ApplyRename(path, name);
            return null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or
                                      InvalidOperationException or Win32Exception or InvalidDataException)
        {
            return error.Message;
        }
    }

    private void ApplyRename(string path, string name)
    {
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.EndsWith('.'))
            throw new ArgumentException("名称不能包含非法字符或以句点结尾。");

        string target = Path.Combine(Path.GetDirectoryName(path)!, name);
        var next = LayoutStore.Load(dataDirectory);
        bool updateLayout = next.RenameItemPath(path, target);
        if (!MoveFileW(path, target))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        if (updateLayout)
        {
            next.Save();
            ReloadViews(next);
        }
    }

    [DllImport("kernel32", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool MoveFileW(string source, string target);

    private static void RunCommand(nint owner, Action command)
    {
        try
        {
            command();
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or
                                          InvalidOperationException or Win32Exception or COMException)
        {
            FenceMenu.ShowError(owner, exception.Message);
        }
    }
}
