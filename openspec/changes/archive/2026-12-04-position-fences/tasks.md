- [x] 1.1 验证几何计算、锁定与取消路径。原生 HWND 与保存矩形一致，取消后布局文件保持原样。
- [x] 1.2 实际窗口验证拖动、八向缩放、保存和重新加载。锁定后禁止移动和缩放，解除锁定恢复操作，列表及网格命令保留锁定状态。
- [x] 1.3 验证跨屏迁移和分辨率归属。双设备布局测试覆盖源设备释放、目标设备 150% DPI 的两种分辨率快照、原映射路径和锁定保留。
- [x] 1.4 通过构建、26 项测试、Native AOT 发布、原生回归冒烟及 OpenSpec 检查。

## 完成记录

2026-12-04，Windows 11 企业版 x64，内部版本 22631，.NET SDK 11.0.100，基线 `0ef3d6f`。

- `dotnet build`：0 个警告、0 个错误，退出 0。`dotnet test --no-build`：Core 25 项、Engine 1 项通过，退出 0。
- `dotnet publish src/DeskKit.App -c Release -r win-x64`：`Generating native code`，退出 0，`DeskKit.exe` 为 4148736 字节。
- `powershell.exe -NoProfile -File tests/smoke/fence-position.ps1`：`move_and_saved=100,80 320x450 -> 128,112 320x450`，八方向均保存。`cancel_restored=True; layout_unchanged=True`、`grid_list_commands_preserve_lock=True`、`locked_move_and_resize_blocked=True; restart_preserved_geometry_and_lock=True`、`unlocked_move_saved=True`、`preview_exit=0`。
- `powershell.exe -NoProfile -File tests/smoke/fence-mapping.ps1`：目录选择、导航、取消映射及源文件保留全部通过，退出 0。
- 实机检测到一块显示器，跨屏拖动和跨屏 DPI 变化未实测。跨屏布局归属、分辨率快照和锁定持久化使用双设备测试数据验证。
