## Context

依据 PRD §3.2 的普通格子、文件夹映射、双击与返回，以及现有 `LayoutStore`、`DirectoryCatalog`、`DirectoryChangeMonitor` 和 `DesktopFenceWindow`。

## Decisions

托盘的映射命令在系统目录选择器接受目录后写入布局。应用入口使用 STA，选择器使用 `IFileOpenDialog` 的只选文件夹和不写入最近文档选项。普通格子与映射格子共享显示器布局和窗口实现，取消映射只从布局快照中删除该格子。当前浏览目录为会话状态，回到根后不再向上导航。[Windows Common Item Dialog](https://learn.microsoft.com/en-us/windows/win32/shell/common-file-dialog)

双击目录在现有窗口内切换快照和监听，双击文件通过 Windows 关联打开。返回和取消映射提供可命名的菜单命令，键盘也可返回。格子几何与界面继续使用既有布局和绘制令牌。

## Risks / Trade-offs

临时目录预览复用生产装配路径，避免操作真实桌面和用户配置。文件状态可能在点击后变化，读取和启动错误在 UI 报告。持久化失败时按已保存布局显示。
