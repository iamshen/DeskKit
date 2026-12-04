using System.Runtime.InteropServices;

namespace DeskKit.App;

internal sealed unsafe partial class TrayIcon
{
    private const uint SearchCommand = 11;
    private const int SearchHotKey = 1;
    private Action<nint>? openSearch;
    private bool searchHotKeyRegistered;

    public void ConfigureSearch(Action<nint> show)
    {
        openSearch = show;
        searchHotKeyRegistered = RegisterHotKey(window, SearchHotKey, 0x4001, 0x58); // MOD_NOREPEAT | MOD_ALT, X
    }

    private void UnregisterSearchHotKey()
    {
        if (searchHotKeyRegistered)
            UnregisterHotKey(window, SearchHotKey);
        searchHotKeyRegistered = false;
    }

    [DllImport("user32")] private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32")] private static extern bool UnregisterHotKey(nint window, int id);
}
