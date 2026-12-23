using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.System.Com;
using Windows.Win32.System.Variant;
using Windows.Win32.UI.Shell;
using ServiceProvider = Windows.Win32.System.Com.IServiceProvider;

namespace DeskKit.Host.Desktop;

internal static partial class DesktopIconPreference
{
    // Hiding Explorer's list leaves its selection active in the desktop background menu.
    internal static unsafe void ClearHiddenSelection(nint list)
    {
        const uint GetSelectedCount = 0x1032; // LVM_GETSELECTEDCOUNT
        if (list == 0 || !HasVisibility(list, hidden: true) ||
            SendMessageTimeout(list, GetSelectedCount, 0, null, SmtoAbortIfHung, 100, out nuint count) == 0 ||
            count == 0 || PInvoke.CoInitializeEx(COINIT.COINIT_APARTMENTTHREADED).Failed)
            return;

        IShellWindows* windows = null;
        IDispatch* desktop = null;
        ServiceProvider* services = null;
        IFolderView* folder = null;
        try
        {
            Guid shellWindows = new("9BA05972-F6A8-11CF-A442-00A0C90A8F39");
            if (PInvoke.CoCreateInstance(shellWindows, null, CLSCTX.CLSCTX_LOCAL_SERVER, out windows).Failed)
                return;

            VARIANT location = default, root = default;
            int hwnd;
            desktop = windows->FindWindowSW(&location, &root, ShellWindowTypeConstants.SWC_DESKTOP,
                &hwnd, ShellWindowFindWindowOptions.SWFO_NEEDDISPATCH);
            if (desktop == null || desktop->QueryInterface(out services).Failed)
                return;

            services->QueryService(IFolderView.IID_Guid, out folder); // SID_SFolderView
            if (folder != null && list == FindExplorerIconList(GetShellWindow()) && HasVisibility(list, hidden: true))
                folder->SelectItem(-1, 4); // SVSI_DESELECTOTHERS
        }
        catch (COMException)
        {
            // Explorer can restart during a click. Retry on the next blank desktop press.
        }
        finally
        {
            if (folder != null) folder->Release();
            if (services != null) services->Release();
            if (desktop != null) desktop->Release();
            if (windows != null) windows->Release();
            PInvoke.CoUninitialize();
        }
    }
}
