using System.ComponentModel;
using System.Runtime.InteropServices;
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
    private long checkedUntil;

    public void EnableCalendarReminders(string directory)
    {
        reminderStore = new CalendarStore(directory);
        checkedUntil = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 60;
        StartReminderTimer();
    }

    public void EnableTodoReminders(string directory, Action<int>? traceDelivery = null)
    {
        todoReminders = new TodoStore(directory);
        todoDeliveryTrace = traceDelivery;
        StartReminderTimer();
    }

    private void StartReminderTimer()
    {
        if (reminderTimerActive)
            return;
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
                bool delivered = item.RemindType == "dialog"
                    ? ReminderMessage(window, body, "桌匣 · 日程提醒", 0x40) != 0
                    : NotifyReminder("日程提醒", body);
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
            bool delivered = first.Dialog
                ? ReminderMessage(window, body, "桌匣 · 待办提醒", 0x40) != 0
                : NotifyReminder("待办提醒", body);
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

    private bool NotifyReminder(string title, string body)
    {
        IconData notification = icon;
        notification.Flags = 0x10; // NIF_INFO
        notification.InfoFlags = 1; // NIIF_INFO
        title.AsSpan().CopyTo(new Span<char>(notification.Title, 64));
        int length = Math.Min(body.Length, 255);
        if (length < body.Length && char.IsHighSurrogate(body[length - 1])) length--;
        body.AsSpan(0, length).CopyTo(new Span<char>(notification.Info, 256));
        return NotifyShell(1, ref notification);
    }

    [DllImport("user32", SetLastError = true)]
    private static extern nuint SetTimer(nint hwnd, nuint id, uint milliseconds, nint callback);
    [DllImport("user32", EntryPoint = "MessageBoxW", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern int ReminderMessage(nint owner, string body, string title, uint flags);
}
