using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Core.Settings;
using DeskKit.Widgets;

namespace DeskKit.App;

internal sealed unsafe partial class TrayIcon
{
    private const nuint WidgetReminderTimer = 0xCE01;
    private CalendarStore? reminderStore;
    private TodoStore? todoReminders;
    private Action<int>? todoDeliveryTrace;
    private const uint PresentReminder = 0x807A;
    private sealed record ReminderPrompt(string Title, string Body, bool Dialog);
    private ReminderPrompt? pendingPrompt;
    private int checkingReminders;
    private bool remindersStopped;
    private string? reminderDatabase;
    private ReminderSourceGate? reminderSources;
    private WidgetReminderSound reminderSound = new(true);
    private long checkedUntil;

    public void EnableCalendarReminders(string directory)
    {
        reminderStore = new CalendarStore(directory);
        checkedUntil = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 60;
        StartReminderTimer(directory);
    }

    public void EnableTodoReminders(string directory, Action<int>? traceDelivery = null)
    {
        todoReminders = new TodoStore(directory);
        todoDeliveryTrace = traceDelivery;
        StartReminderTimer(directory);
    }

    public void ApplyReminderSound(WidgetReminderSound sound) => reminderSound = sound;

    private void StartReminderTimer(string directory)
    {
        if (reminderDatabase is not null)
            return;
        try { reminderSound = WidgetReminderSound.Read(directory); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine(error.Message);
        }
        if (SetTimer(window, WidgetReminderTimer, 5000, 0) == 0)
            throw new Win32Exception();
        reminderDatabase = Path.Combine(directory, "deskkit.db");
        reminderSources = new ReminderSourceGate(reminderDatabase);
    }

    private void CheckWidgetReminders()
    {
        if (!File.Exists(reminderDatabase) || Interlocked.Exchange(ref checkingReminders, 1) != 0) return;
        _ = Task.Run(() =>
        {
            try
            {
                long until = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 1;
                if (reminderSources?.CanSkip(until) == true)
                {
                    // Advance the calendar's window just as a successful empty scan would.
                    checkedUntil = until;
                    return;
                }
                if (!CheckCalendarReminders() && !Volatile.Read(ref remindersStopped))
                    CheckTodoReminders();
            }
            finally { Volatile.Write(ref checkingReminders, 0); }
        });
    }

    private bool CheckCalendarReminders()
    {
        if (reminderStore is null) return false;
        bool submitted = false;
        try
        {
            long until = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 1;
            long from = Math.Min(checkedUntil, until - 1);
            bool success = true;
            foreach (var item in reminderStore.DueReminders(from, until))
            {
                if (item.EndAt <= until - 1) continue;
                string body = $"{DateTimeOffset.FromUnixTimeSeconds(item.StartAt).ToLocalTime():M月d日 HH:mm}  {item.Title}";
                bool delivered = DeliverReminder("日程提醒", body, item.RemindType == "dialog");
                if (delivered)
                {
                    submitted = true;
                    reminderStore.MarkReminderDelivered(item);
                }
                else success = false;
            }
            if (success) checkedUntil = until;
        }
        catch (Exception error) when (TodoPanel.IsOperationError(error))
        {
            System.Diagnostics.Debug.WriteLine(error.Message);
        }
        return submitted;
    }

    private void CheckTodoReminders()
    {
        if (todoReminders is null) return;
        try
        {
            var due = todoReminders.DueReminders(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            if (due.Count == 0) return;
            DueTodoReminder first = due[0];
            var batch = due.Where(task => task.Dialog == first.Dialog).ToArray();
            string body = $"{DateTimeOffset.FromUnixTimeSeconds(first.DueAt).ToLocalTime():M月d日 HH:mm}  {first.Content}";
            if (batch.Length > 1)
                body = $"有 {batch.Length} 项待办已到期。{Environment.NewLine}{body}";
            bool delivered = DeliverReminder("待办提醒", body, first.Dialog);
            if (delivered)
            {
                todoReminders.MarkRemindersDelivered(batch);
                todoDeliveryTrace?.Invoke(batch.Length);
            }
        }
        catch (Exception error) when (TodoPanel.IsOperationError(error))
        {
            System.Diagnostics.Debug.WriteLine(error.Message);
        }
    }

    private bool DeliverReminder(string title, string body, bool dialog)
    {
        if (Volatile.Read(ref remindersStopped))
            return false;
        Volatile.Write(ref pendingPrompt, new ReminderPrompt(title, body, dialog));
        try { return SendMessageW(Volatile.Read(ref window), PresentReminder, 0, 0) != 0; }
        finally { Interlocked.Exchange(ref pendingPrompt, null); }
    }

    [DllImport("user32", ExactSpelling = true)]
    private static extern nint SendMessageW(nint hwnd, uint message, nuint wp, nint lp);

    private bool PresentPendingReminder()
    {
        var prompt = Interlocked.Exchange(ref pendingPrompt, null);
        if (prompt is null || remindersStopped)
            return false;
        var (title, body, dialog) = prompt;
        if (!dialog)
            return NotifyReminder(title, body);
        title = $"DeskKit · {title}";
        return reminderSound.Enabled
            ? WindowIcon.Message(window, body, title, 0x40) != 0
            : ShowQuietReminder(title, body);
    }

    private bool NotifyReminder(string title, string body)
    {
        const uint Information = 1, NoSound = 0x10;
        IconData notification = icon;
        notification.Flags = 0x10; // NIF_INFO
        notification.InfoFlags = Information | (reminderSound.Enabled ? 0 : NoSound);
        title.AsSpan().CopyTo(new Span<char>(notification.Title, 64));
        int length = Math.Min(body.Length, 255);
        if (length < body.Length && char.IsHighSurrogate(body[length - 1])) length--;
        body.AsSpan(0, length).CopyTo(new Span<char>(notification.Info, 256));
        return NotifyShell(1, ref notification);
    }

    private bool ShowQuietReminder(string title, string body)
    {
        using var template = new NativeDialogTemplate(title, 236, 101, 2);
        const uint control = 0x50010000, readOnlyMultiline = 0x00200844;
        template.Item(10, 10, 216, 57, 200, 0x81, body, control | readOnlyMultiline);
        template.Item(175, 74, 51, 17, 1, 0x80, "确定", control | 1);
        fixed (byte* buffer = template.Bytes())
            return DialogBoxIndirectParamW(module, buffer, window, &QuietReminderProc, 0) == 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint QuietReminderProc(nint hwnd, uint message, nuint wParam, nint _)
    {
        if (message == 0x110) // WM_INITDIALOG
        {
            WindowIcon.Apply(hwnd);
            FitReminder(hwnd);
            SetFocus(GetDlgItem(hwnd, 1));
            return 0;
        }
        if (message == 0x10 || (message == 0x111 && (ushort)wParam is 1 or 2))
        {
            EndDialog(hwnd, 1);
            return 1;
        }
        return 0;
    }

    private static void FitReminder(nint dialog)
    {
        nint body = GetDlgItem(dialog, 200);
        int lines = (int)SendMessageW(body, 0xba, 0, 0); // EM_GETLINECOUNT includes wrapped lines.
        if (lines is < 1 or > 7) return;

        // A dialog font line is 8 DLU. At the limit verify the actual wrapped line height.
        int height = Math.Min(57, lines * 9 + 3);
        var bodyRect = new Rect { Left = 10, Top = 10, Right = 216, Bottom = height };
        var button = new Rect { Left = 175, Top = 17 + height, Bottom = 57 - height };
        if (!MapDialogRect(dialog, ref bodyRect) || !MapDialogRect(dialog, ref button) ||
            !GetWindowRect(dialog, out var outer)) return;

        if (lines > 1)
        {
            nint second = SendMessageW(body, 0xbb, 1, 0); // EM_LINEINDEX
            int lineHeight = (int)SendMessageW(body, 0xd6, (nuint)second, 0) >> 16; // EM_POSFROMCHAR
            if (lineHeight <= 0 || lineHeight * lines > bodyRect.Bottom) return;
        }
        ShowScrollBar(body, 1, false);
        SetWindowPos(body, 0, bodyRect.Left, bodyRect.Top, bodyRect.Right, bodyRect.Bottom, 0x14);
        SetWindowPos(GetDlgItem(dialog, 1), 0, button.Left, button.Top, 0, 0, 0x15);
        SetWindowPos(dialog, 0, outer.Left, outer.Top + button.Bottom / 2,
            outer.Right - outer.Left, outer.Bottom - outer.Top - button.Bottom, 0x14);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32")] private static extern bool MapDialogRect(nint dialog, ref Rect rect);
    [DllImport("user32")] private static extern bool GetWindowRect(nint window, out Rect rect);
    [DllImport("user32")] private static extern bool ShowScrollBar(nint window, int bar, bool show);
    [DllImport("user32")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32", SetLastError = true)]
    private static extern nuint SetTimer(nint hwnd, nuint id, uint milliseconds, nint callback);
    [DllImport("user32", ExactSpelling = true)]
    private static extern nint DialogBoxIndirectParamW(nint module, byte* template, nint owner,
        delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint> procedure, nint data);
    [DllImport("user32")]
    private static extern bool EndDialog(nint hwnd, nint result);
    [DllImport("user32")]
    private static extern nint GetDlgItem(nint hwnd, int id);
    [DllImport("user32")]
    private static extern nint SetFocus(nint hwnd);
}
