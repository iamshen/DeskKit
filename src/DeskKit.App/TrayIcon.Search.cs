using System.Globalization;
using System.Runtime.InteropServices;
using DeskKit.Core.Layouts;

namespace DeskKit.App;

internal sealed unsafe partial class TrayIcon
{
    private const uint SearchCommand = 11;
    private int searchHotKeyId = 1;
    private Action<nint>? openSearch;
    private bool searchHotKeyRegistered;
    public bool HasSearch => openSearch is not null;
    public string SearchShortcut { get; private set; } = "Alt+X";

    private static (uint Modifiers, uint Key, string Name) ParseShortcut(string value)
    {
        var parts = value.Trim().ToUpperInvariant().Split('+', StringSplitOptions.TrimEntries);
        uint mods = 0;
        foreach (string part in parts[..^1])
        {
            uint bit = part switch { "ALT" => 1, "CTRL" => 2, "SHIFT" => 4, "WIN" => 8, _ => 0 };
            if (bit == 0 || (mods & bit) != 0) throw InvalidShortcut();
            mods |= bit;
        }
        string key = parts[^1];
        uint vk;
        if (key.Length == 1 && char.IsAsciiLetterOrDigit(key[0])) vk = key[0];
        else if (key.StartsWith('F') && int.TryParse(key.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out int fn)
            && fn is >= 1 and <= 24 && fn != 12)
        {
            vk = (uint)(0x70 + fn - 1);
            key = "F" + fn.ToString(CultureInfo.InvariantCulture);
        }
        else throw InvalidShortcut();
        if (mods == 0) throw InvalidShortcut();
        string name = ((mods & 2) != 0 ? "Ctrl+" : "") + ((mods & 1) != 0 ? "Alt+" : "") +
            ((mods & 4) != 0 ? "Shift+" : "") + ((mods & 8) != 0 ? "Win+" : "") + key;
        return (mods | 0x4000, vk, name);
    }

    private static InvalidOperationException InvalidShortcut() => new("请输入组合键，例如 Ctrl+Alt+K。");

    public void ConfigureSearch(Action<nint> show, string directory, bool registerHotkey = true)
    {
        openSearch = show;
        if (!registerHotkey)
            return;
        var shortcut = ParseShortcut("Alt+X");
        try { shortcut = ParseShortcut(LayoutStore.Load(directory).SearchHotkey); }
        catch (InvalidOperationException) { } // Older layouts can contain unsupported key names.
        SearchShortcut = shortcut.Name;
        searchHotKeyRegistered = RegisterHotKey(window, searchHotKeyId, shortcut.Modifiers, shortcut.Key);
    }

    public void ChangeSearchShortcut(string directory, string value)
    {
        var shortcut = ParseShortcut(value);
        if (searchHotKeyRegistered && shortcut.Name == SearchShortcut) return;
        int nextId = searchHotKeyId == 1 ? 2 : 1;
        if (!RegisterHotKey(window, nextId, shortcut.Modifiers, shortcut.Key))
            throw new InvalidOperationException("Windows 无法注册此组合键，请选择其他快捷键。");
        try
        {
            var layout = LayoutStore.Load(directory);
            layout.SetSearchHotkey(shortcut.Name);
            Directory.CreateDirectory(directory);
            layout.Save();
        }
        catch
        {
            UnregisterHotKey(window, nextId);
            throw;
        }
        UnregisterSearchHotKey();
        searchHotKeyId = nextId;
        searchHotKeyRegistered = true;
        SearchShortcut = shortcut.Name;
    }

    private void UnregisterSearchHotKey()
    {
        if (searchHotKeyRegistered) UnregisterHotKey(window, searchHotKeyId);
        searchHotKeyRegistered = false;
    }

    [DllImport("user32")] private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32")] private static extern bool UnregisterHotKey(nint window, int id);
}
