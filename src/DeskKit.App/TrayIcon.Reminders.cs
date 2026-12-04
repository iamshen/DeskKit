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
    private bool checkingReminders;
    private bool reminderTimerActive;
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
        if (reminderTimerActive)
            return;
        try { reminderSound = WidgetReminderSound.Read(directory); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine(error.Message);
        }
        if (SetTimer(window, WidgetReminderTimer, 5000, 0) == 0)
            throw new Win32Exception();
        reminderTimerActive = true;
    }

    private void CheckWidgetReminders()
    {
        if (checkingReminders) return;
        checkingReminders = true;
        try
        {
            if (!CheckCalendarReminders())
                CheckTodoReminders();
        }
        finally { checkingReminders = false; }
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
        if (!dialog)
            return NotifyReminder(title, body);
        title = $"桌匣 · {title}";
        return reminderSound.Enabled
            ? ReminderMessage(window, body, title, 0x40) != 0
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
        template.Item(10, 10, 216, 57, 200, 0x81, body, control | readOnlyMultiline, 0x200);
        template.Item(175, 74, 51, 17, 1, 0x80, "确定", control | 1);
        fixed (byte* buffer = template.Bytes())
            return DialogBoxIndirectParamW(module, buffer, window, &QuietReminderProc, 0) == 1;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint QuietReminderProc(nint hwnd, uint message, nuint wParam, nint _)
    {
        if (message == 0x110) // WM_INITDIALOG
        {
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

    [DllImport("user32", SetLastError = true)]
    private static extern nuint SetTimer(nint hwnd, nuint id, uint milliseconds, nint callback);
    [DllImport("user32", EntryPoint = "MessageBoxW", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int ReminderMessage(nint owner, string body, string title, uint flags);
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
