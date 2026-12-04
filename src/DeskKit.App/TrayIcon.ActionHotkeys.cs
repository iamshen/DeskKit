using System.Text.Json.Nodes;
using DeskKit.Core.Settings;

namespace DeskKit.App;

internal sealed unsafe partial class TrayIcon
{
    private readonly ActionHotkey noteHotkey = new(3, "new_note", "新建便签");
    private readonly ActionHotkey visibilityHotkey = new(5, "toggle_fences", "桌面显隐");

    public bool CanConfigureNoteHotkey => NewNote is not null;
    public bool CanConfigureVisibilityHotkey => ToggleFences is not null;
    public string NewNoteShortcut => noteHotkey.Shortcut;
    public string VisibilityShortcut => visibilityHotkey.Shortcut;

    public void ConfigureActionHotkeys(string directory)
    {
        try
        {
            var shortcuts = SettingsDocument.Read(directory)["shortcuts"] as JsonObject;
            if (CanConfigureNoteHotkey)
                noteHotkey.Restore(window, shortcuts);
            if (CanConfigureVisibilityHotkey)
                visibilityHotkey.Restore(window, shortcuts);
        }
        catch (Exception error) when (SettingsCenter.IsSettingsError(error))
        {
            // An unreadable preference file does not prevent the desktop from starting.
        }
    }

    public void ChangeNoteHotkey(string directory, string value) => noteHotkey.Change(window, directory, value);
    public void ChangeVisibilityHotkey(string directory, string value) => visibilityHotkey.Change(window, directory, value);

    private bool DispatchHotkey(nuint id)
    {
        if (searchHotKeyRegistered && id == (nuint)searchHotKeyId)
            Command(SearchCommand);
        else if (noteHotkey.Matches(id))
            Command(NoteCommand);
        else if (visibilityHotkey.Matches(id))
            Command(ToggleFencesCommand);
        else
            return false;
        return true;
    }

    private sealed class ActionHotkey(int firstId, string settingsKey, string label)
    {
        private readonly int startId = firstId;
        private int id = firstId;
        public bool Registered { get; private set; }
        public string Shortcut { get; private set; } = "";

        public bool Matches(nuint candidate) => Registered && candidate == (nuint)id;

        public void Restore(nint window, JsonObject? shortcuts)
        {
            if (shortcuts?[settingsKey] is not JsonValue setting || !setting.TryGetValue<string>(out var value) ||
                string.IsNullOrWhiteSpace(value))
                return;

            try
            {
                var chord = ParseShortcut(value);
                Shortcut = chord.Name;
                Registered = RegisterHotKey(window, id, chord.Modifiers, chord.Key);
            }
            catch (InvalidOperationException) { }
        }

        public void Change(nint window, string directory, string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                Write(directory, null);
                Unregister(window);
                Shortcut = "";
                return;
            }

            var chord = ParseShortcut(value);
            if (Registered && chord.Name == Shortcut)
                return;

            int nextId = id == startId ? startId + 1 : startId;
            if (!RegisterHotKey(window, nextId, chord.Modifiers, chord.Key))
                throw new InvalidOperationException($"Windows 无法注册{label}组合键，请选择其他快捷键。");

            try { Write(directory, chord.Name); }
            catch
            {
                UnregisterHotKey(window, nextId);
                throw;
            }
            Unregister(window);
            id = nextId;
            Registered = true;
            Shortcut = chord.Name;
        }

        private void Write(string directory, string? value) => SettingsDocument.Update(directory, document =>
        {
            if (document["shortcuts"] is null)
                document["shortcuts"] = new JsonObject();
            if (document["shortcuts"] is not JsonObject shortcuts)
                throw new InvalidDataException("快捷键设置必须为对象。");
            if (value is null)
                shortcuts.Remove(settingsKey);
            else
                shortcuts[settingsKey] = value;
        });

        public void Unregister(nint window)
        {
            if (Registered)
                UnregisterHotKey(window, id);
            Registered = false;
        }
    }
}
