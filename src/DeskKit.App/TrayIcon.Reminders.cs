using System.ComponentModel;
using System.Runtime.InteropServices;
using DeskKit.Widgets;

namespace DeskKit.App;

internal sealed unsafe partial class TrayIcon
{
    private const nuint CalendarReminderTimer = 0xCE01;
    private CalendarStore? reminderStore;
    private bool checkingReminders;
    private long checkedUntil;

    public void EnableCalendarReminders(string directory)
    {
        reminderStore = new CalendarStore(directory);
        checkedUntil = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 60;
        if (SetTimer(window, CalendarReminderTimer, 5000, 0) == 0)
            throw new Win32Exception();
    }

    private void CheckCalendarReminders()
    {
        if (checkingReminders || reminderStore is null) return;
        checkingReminders = true;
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
                    : NotifyReminder(body);
                if (delivered) reminderStore.MarkReminderDelivered(item);
                else success = false;
            }
            if (success) checkedUntil = until;
        }
        catch (Exception error) when (TodoPanel.IsOperationError(error))
        {
            System.Diagnostics.Debug.WriteLine(error.Message);
        }
        finally { checkingReminders = false; }
    }

    private bool NotifyReminder(string body)
    {
        IconData notification = icon;
        notification.Flags = 0x10; // NIF_INFO
        notification.InfoFlags = 1; // NIIF_INFO
        "日程提醒".AsSpan().CopyTo(new Span<char>(notification.Title, 64));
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
