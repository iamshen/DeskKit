## 1. 桌面菜单注册

- [x] 1.1 接通静态级联注册、开关与现有宿主动作。
- [x] 1.2 在临时应用蜂巢核对注册及移除，并用 Native AOT 程序复验已注册动词转交。

## 完成记录

- `dotnet build` 成功，0 个警告、0 个错误。`dotnet test` 通过 Core 40 项、Engine 1 项。
- 在待办面板基线 `6c99ee4` 上复跑 `dotnet publish src/DeskKit.App -c Release -r win-x64`，完成原生代码生成，`DeskKit.exe` 为 5,214,208 字节。桌面菜单托盘命令 ID 为 8，待办为 7。
- `dotnet publish tests/smoke/desktop-menu -c Release -r win-x64` 完成原生代码生成。执行 `tests/smoke/desktop-menu/bin/Release/net11.0-windows/win-x64/publish/DesktopMenuSmoke.exe src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/DeskKit.exe` 返回 0。
- `Application hive only: enabled, updated, removed 5 verbs; preserved sibling and unowned entries.`
- `Native DeskKit.exe relayed 5 verbs, kept ACTIVATE and PING, rejected invalid commands, and handled offline exit.`
- 空布局临时便携副本通过 `tests/smoke/tray.ps1` 与 `tests/smoke/single-instance.ps1`，确认托盘重启退出清理、单实例 ACL、唤醒与锁释放。`tests/smoke/todo-panel.ps1` 通过新增、勾选、关闭重开及进程重启。`openspec validate --all --strict` 通过 30 项。
- 验收使用临时应用蜂巢与监听进程。实际 Explorer 菜单呈现及各动作的桌面效果留待交互验证。
