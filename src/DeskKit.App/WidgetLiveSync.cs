using System.Runtime.InteropServices;
using DeskKit.Core.Settings;
using DeskKit.Widgets;
using Microsoft.Data.Sqlite;

namespace DeskKit.App;

internal sealed class WidgetLiveSync(string directory, TrayIcon tray, NoteSession notes, TodoPanelSession todos,
    CalendarPanel calendar, QuickSearchSession search) : IDisposable
{
    private readonly WidgetSync sync = new(directory);
    private readonly WidgetSyncMonitor monitor = new(directory, tray.WakeWidgetSync);
    [ThreadStatic] private static int modalEdits;
    private bool refreshPending;
    private int retries;

    public void Start()
    {
        tray.ApplyWidgetSync = Apply;
        Program.ConfigureWidgetMonitor(monitor, directory);
        if (sync.HasPending)
            tray.WakeWidgetSync();
    }

    public void Configure(string? folder)
    {
        monitor.Configure(folder);
        if (sync.HasPending)
            tray.WakeWidgetSync();
    }

    private void Apply(bool notification)
    {
        if (notification)
            retries = 0;
        if (!refreshPending && !sync.HasPending)
            return;
        if (modalEdits != 0 || !WindowEnabled(tray.Handle) || HasMenuOrMove() ||
            notes.HasDraft || todos.HasDraft || calendar.HasDraft)
        {
            tray.RetryWidgetSync();
            return;
        }

        try
        {
            if (!refreshPending && !sync.ApplyPending(WidgetSyncFolder.Read(directory)))
                return;
            refreshPending = true;
            notes.Reload(tray.Handle);
            todos.Reload();
            calendar.Reload();
            search.ReloadWidgets();
            refreshPending = false;
        }
        catch (Exception error) when (SettingsCenter.IsSettingsError(error))
        {
            if (error is SqliteException { SqliteErrorCode: 5 or 6 } ||
                error is IOException io && ((io.HResult & 0xFFFF) is 32 or 33 || ++retries <= 3))
                tray.RetryWidgetSync();
            else
                tray.ReportWidgetSync(error.Message);
        }
    }

    public void Dispose()
    {
        monitor.Dispose();
        tray.ApplyWidgetSync = null;
    }

    internal static bool WindowEnabled(nint window) => window == 0 || IsWindowEnabled(window);

    internal readonly ref struct ModalEdit
    {
        public ModalEdit() => modalEdits++;
        public void Dispose() => modalEdits--;
    }

    private static bool HasMenuOrMove()
    {
        GuiThread info = new() { Size = (uint)Marshal.SizeOf<GuiThread>() };
        return GetGUIThreadInfo(GetCurrentThreadId(), ref info) && (info.Flags & 0x1E) != 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GuiThread
    {
        public uint Size, Flags;
        public nint Active, Focus, Capture, MenuOwner, MoveSize, Caret;
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32", ExactSpelling = true)] private static extern bool IsWindowEnabled(nint window);
    [DllImport("user32", ExactSpelling = true)] private static extern bool GetGUIThreadInfo(uint thread, ref GuiThread info);
    [DllImport("kernel32", ExactSpelling = true)] private static extern uint GetCurrentThreadId();
}
