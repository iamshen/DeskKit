## Context
TrayIcon.DesktopMenu.cs 将 Explorer 显隐、映射、退出转换为托盘相同的三个命令。Program.cs 的显隐入口调用 ToggleDesktopVisibility(false)，FenceSession.ToggleVisibility 切换格子窗口和投放目标，恢复格子时也恢复先前随双击关闭的组件。关闭格子不会新隐藏便签、待办及日历，原生图标接管由独立生命周期管理。

## Decisions
托盘与经典菜单在 DesktopMenuActions 共用常量；C++ 一级菜单保持同名。统一使用「映射文件夹到桌面」「隐藏或显示桌面格子」「退出并恢复原生桌面」。快捷键设置采用「隐藏或显示桌面格子（留空停用）」；命令 ID 与持久化键维持现状。使用原有 CanUndoOrganization 状态驱动托盘原生禁用标记。

以功能范围排列托盘原生菜单：桌面整理与格子，月历/待办/新建便签/便签回收站/搜索，设置与桌面菜单集成，重启/更新/退出。分组仅在两侧均有可用功能入口时显示分隔线。

## Risks / Trade-offs
编译对应一级菜单 DLL 与 App，确认原生菜单文案与状态。撤销测试覆盖初始、整理后及再次编辑导致不可用的条件；原有实际命令执行继续使用既有回归。
