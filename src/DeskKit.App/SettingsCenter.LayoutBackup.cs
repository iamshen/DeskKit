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
        if (!WindowIcon.Prompt(hwnd, "恢复布局与规则", "恢复这份备份？",
                "当前布局和整理规则将被替换。未保存的设置会丢弃。", "恢复布局与规则", warning: true))
            return;

        backup.Restore(directory);
        if (layoutRestored is null)
            WindowIcon.Prompt(hwnd, "恢复布局与规则", "恢复完成", "重启 DeskKit 后生效。", information: true);
        EndDialog(hwnd, 0);
        layoutRestored?.Invoke();
    }
}
