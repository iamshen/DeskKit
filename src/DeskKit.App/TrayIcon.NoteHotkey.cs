using System.Text.Json.Nodes;
using DeskKit.Core.Settings;

namespace DeskKit.App;

internal sealed unsafe partial class TrayIcon
{
    private int noteHotkeyId = 3;
    private bool noteHotkeyRegistered;
    public bool CanConfigureNoteHotkey => NewNote is not null;
    public string NewNoteShortcut { get; private set; } = "";

    public void ConfigureNoteHotkey(string directory)
    {
        try
        {
            if (SettingsDocument.Read(directory)["shortcuts"] is not JsonObject shortcuts ||
                shortcuts["new_note"] is not JsonValue setting || !setting.TryGetValue<string>(out var value) ||
                string.IsNullOrWhiteSpace(value))
                return;
            var chord = ParseShortcut(value);
            NewNoteShortcut = chord.Name;
            noteHotkeyRegistered = RegisterHotKey(window, noteHotkeyId, chord.Modifiers, chord.Key);
        }
        catch (Exception error) when (SettingsCenter.IsSettingsError(error))
        {
            // Ignore malformed saved shortcuts on startup.
        }
    }

    public void ChangeNoteHotkey(string directory, string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            WriteNoteHotkey(directory, null);
            UnregisterNoteHotkey();
            NewNoteShortcut = "";
            return;
        }

        var chord = ParseShortcut(value);
        if (noteHotkeyRegistered && chord.Name == NewNoteShortcut)
            return;

        int nextId = noteHotkeyId == 3 ? 4 : 3;
        if (!RegisterHotKey(window, nextId, chord.Modifiers, chord.Key))
            throw new InvalidOperationException("Windows 无法注册此便签组合键，请选择其他快捷键。");

        try { WriteNoteHotkey(directory, chord.Name); }
        catch
        {
            UnregisterHotKey(window, nextId);
            throw;
        }
        UnregisterNoteHotkey();
        noteHotkeyId = nextId;
        noteHotkeyRegistered = true;
        NewNoteShortcut = chord.Name;
    }

    private static void WriteNoteHotkey(string directory, string? value) => SettingsDocument.Update(directory, document =>
    {
        if (document["shortcuts"] is null)
            document["shortcuts"] = new JsonObject();
        if (document["shortcuts"] is not JsonObject shortcuts)
            throw new InvalidDataException("快捷键设置必须为对象。");
        if (value is null)
            shortcuts.Remove("new_note");
        else
            shortcuts["new_note"] = value;
    });

    private void UnregisterNoteHotkey()
    {
        if (noteHotkeyRegistered)
            UnregisterHotKey(window, noteHotkeyId);
        noteHotkeyRegistered = false;
    }
}
