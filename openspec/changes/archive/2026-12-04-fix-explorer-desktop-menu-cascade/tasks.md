## 验收

- [x] 正式发布 App 和私有蜂巢冒烟工具，核对旧菜单修复、注册链接、外部同名项保护。
- [x] Windows Sandbox 实际启用、展开 Explorer 级联、点击新建桌面便签，覆盖已有宿主及冷启动。
- [x] 实际点击退出恢复，关闭集成后原菜单、源文件、Explorer 图标与偏好保持正确。

基线 `f6e241a` 的正式 Native AOT 在 Windows Sandbox 22621 通过真实鼠标路线显示了 `DeskKit 桌匣` 顶层项。Explorer 的 `GetSubMenu` 返回空，点击顶层项后菜单直接消失。[基线来宾输出](explorer-menu-baseline.txt)

修复候选基于 `1bba6ca`，SDK 11.0.100。`dotnet publish src/DeskKit.App -c Release -r win-x64` 和 `dotnet publish tests/smoke/desktop-menu -c Release -r win-x64` 均通过。正式 DeskKit.exe 为 7,294,464 B，SHA-256 为 `cbc7244debe83f6b0c1e0812e587c7ade434ebf32a2da351fc966fd0cb7951f9`。本机执行 `DesktopMenuSmoke.exe <DeskKit.exe> --registry-only`，确认八个动词、缺少值的同路径旧注册升级、移除自有注册以及保护无关和其他安装路径的注册。未使用本机正式宿主互斥。

在隔离来宾运行 `python -X utf8 -B tests/smoke/explorer-desktop-menu-sandbox.py --app <DeskKit.exe> --output <JSON> --screenshot <PNG>`。正常非便携宿主无测试开关，使用一个仅包含临时文件的已重定向桌面。设置选择常规页后以真实鼠标点击开关和保存。以 Shift 配合鼠标右键打开来宾 Explorer 经典桌面菜单，读回实际 `HMENU`，以屏幕坐标核对菜单命中后点击命令。[微软公开的经典菜单输入方式](https://support.microsoft.com/en-us/accessibility/windows/keyboard-shortcuts-in-windows)

- Explorer 显示全部八项，Explorer 接收真实鼠标事件并转交新建桌面便签动作，运行宿主 PID 6772 随后显示一张原生便签。点击退出后进程正常退出，原生图标列表和偏好恢复，图标恢复记录清空。
- 菜单保持启用，在宿主已退出时从同一 Explorer 菜单再次点击新建便签。新宿主 PID 6084 恢复第一张并创建第二张。常规设置关闭后 HKCU 自有菜单组整组移除，Explorer 其他菜单行与启用前逐项一致。最后退出恢复图标及偏好，源目录条目和文件 SHA-256 保持原值。
- Windows Sandbox 实测 build 22621，状态 `PASS`，stderr 为空。24H2+ 的实机 Shell 菜单尚待单独验证。[来宾结构化记录](explorer-menu.json) · [Explorer 实际级联截图](explorer-menu.png)
