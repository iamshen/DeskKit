using DeskKit.Shell.Desktop;

namespace DeskKit.App;

internal sealed partial class SettingsCenter
{
    private const ushort PortableModeId = 143, DataDirectoryLabelId = 144, DataDirectoryId = 145, OpenDataDirectoryId = 146;

    private void OpenDataDirectory()
    {
        if (!Directory.Exists(directory))
            throw new DirectoryNotFoundException("当前数据目录已不存在。");

        SearchPathActions.Open(directory);
    }
}
