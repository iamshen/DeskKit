- [x] 1.1 对齐完整入口文案、分组顺序与撤销项原生状态，保留命令身份和行为。
- [x] 1.2 Release 构建与静态/注册夹具检查。
- [x] 1.3 AOT 与一级菜单 DLL 构建，隔离沙盒复验菜单名称、状态和现有命令。

在隔离工作树执行 `dotnet build src/DeskKit.App -c Release --nologo`，返回 0，0 警告 0 错误，1.24 秒；`dotnet build tests/smoke/desktop-menu -c Release --nologo`，返回 0，0 警告 0 错误，0.73 秒。执行 `dotnet run --project tests/smoke/desktop-menu -c Release -- src/DeskKit.App/bin/Release/net11.0-windows/DeskKit.exe --registry-only` 返回 0，独立注册 hive 的启动项、10 个 verb 注册更新与清理、同级及非自有项保留均通过。Python compile 检查通过。
在 `src/DeskKit.Shell/bin/ui-menu-check` 放入原生菜单的 DesktopPrimaryMenu.cpp、build.cmd 后执行 `cmd /d /c build.cmd` 返回 0，生成 155648 字节 DeskKit.DesktopPrimaryMenu.dll。仅编译，未注册或签名。最终 AOT、正式版本身份 DLL 及隔离 UI 检查待主控。

加入按功能分组后再运行 App Release 构建，返回 0，0 警告 0 错误，1.18 秒。新增 tray-menu-layout.py 检查正常宿主真实菜单 ID 与分隔、截图；undo-organization.py 检查格子预览缺少轻办公时的原生顺序。两个脚本及更新的 Explorer 菜单脚本均通过 Python compile；沙盒尚待主控。

### 集成复验

Windows x64，.NET 11.0.100。以本案严格校验、Release 构建和测试、应用 Native AOT 发布为基线。

- `openspec validate 2026-12-22-align-desktop-menu-labels --strict`、`dotnet build DeskKit.slnx -c Release`、`dotnet test DeskKit.slnx -c Release --no-build`、`dotnet publish src/DeskKit.App -c Release -r win-x64` 均退出 0。构建 0 警告，Core 73/73，Engine 1/1。
- tray-menu-layout.py、undo-organization.py 退出 0，原生四组、三条分隔线、空组省略及撤销状态正常。dotnet run --project tests/smoke/desktop-menu -c Release -- DeskKit.exe --registry-only 对隔离 hive 10 个动词通过，Native/build.cmd 返回 0。未在实体 Explorer 注册一级菜单，非公测载荷不出现更新命令。
- 通过 scripts/run-sandbox.ps1 串行验收，使用隔离数据。截图为 96 DPI。来宾缩放范围仅 100%，未验证 125%、150% 和实际跨屏。
