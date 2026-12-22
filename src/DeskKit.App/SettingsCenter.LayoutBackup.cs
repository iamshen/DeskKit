using DeskKit.Core.Layouts;

namespace DeskKit.App;

internal sealed partial class SettingsCenter
{
    private const ushort ExportLayoutBackupId = 140, ImportLayoutBackupId = 141, LayoutBackupStatusId = 142;
    private const string ExportBackupTitle = "导出布局与规则备份";
    private const string ImportBackupTitle = "导入布局与规则备份";

    private void ExportLayoutBackup(nint hwnd)
    {
        string? destination = NativeFilePicker.Choose(hwnd, null, $"DeskKit-备份-{DateTime.Today:yyyy-MM-dd}",
            "json", ExportBackupTitle, "DeskKit 备份");
        if (destination is null)
            return;

        LayoutBackup.Export(directory, destination);
        SetWindowTextW(GetDlgItem(hwnd, LayoutBackupStatusId), "已导出布局与规则备份。");
    }

    private void ImportLayoutBackup(nint hwnd)
    {
        string? source = NativeFilePicker.Choose(hwnd, null, "", "json", ImportBackupTitle, "DeskKit 备份", save: false);
        if (source is null)
            return;

        LayoutBackup backup = LayoutBackup.Read(source);
        if (WindowIcon.Message(hwnd, "导入会替换当前布局和整理规则。未保存的设置会丢弃。是否继续？", "恢复布局与规则", 0x124) != 6)
            return;

        backup.Restore(directory);
        if (layoutRestored is null)
            WindowIcon.Message(hwnd, "已恢复布局与规则。重启 DeskKit 后生效。", "恢复布局与规则", 0x40);
        EndDialog(hwnd, 0);
        layoutRestored?.Invoke();
    }
}
