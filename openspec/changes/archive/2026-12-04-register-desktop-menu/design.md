## Context

依据 PRD §3.3 的桌面空白菜单。项目当前已有整理、新建格子、映射文件夹、显示或隐藏格子及退出；格子文件右键另有独立 Shell 入口。

## Decisions

- 默认关闭。托盘开关只修改当前用户 Classes 下 `DesktopBackground\Shell\DeskKit.DesktopMenu` 自有级联路径。采用 Windows 静态 `ExtendedSubCommandsKey`，并通知 Shell 重新读取。[Microsoft Learn](https://learn.microsoft.com/en-us/windows/win32/shell/how-to-create-cascading-menus-with-the-extendedsubcommandskey-registry-entry)
- 每条菜单项直接启动带固定动词的 `DeskKit.exe --desktop-menu-action`。重复实例通过现有用户和会话隔离的管道转交。命令入队后通过自有托盘窗口通知，让正常宿主在 UI 线程调用现有方法。主实例缺席时可启动处理动作，退出动词在无宿主时直接结束。
- 命令清单仅注册存在真实入口的功能。新建便签、全局搜索、设置中心待相应独立提案交付后加入清单及宿主分派。
- 注册验收对通过 `RegLoadAppKeyW` 打开的临时应用蜂巢执行，读回命令和关闭结果。产品命令转交用临时管道监听进程承接，该进程短暂使用产品实例锁与当前会话管道。[Microsoft Learn](https://learn.microsoft.com/en-us/windows/win32/api/winreg/nf-winreg-regloadappkeyw)

## Risks / Trade-offs

Windows 11 的经典菜单可从“显示更多选项”打开。便携程序迁移后通过托盘开关重新注册命令路径。Explorer 菜单呈现和宿主窗口操作需在允许临时打开当前用户集成的交互桌面验收。
