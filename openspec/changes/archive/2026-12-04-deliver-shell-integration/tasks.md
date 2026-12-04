## 1. 本环境的集成验收

- [x] 3.1 [JSON 自动分类](../2026-12-04-classify-desktop-items/tasks.md)与[一键整理](../2026-12-04-organize-desktop-fences/tasks.md)，源文件完整。
- [x] 3.2 [格子文件原生右键](../2026-12-04-forward-file-context-menu/tasks.md)及第三方扩展。
- [x] 3.3 [标准 OLE 文件拖出](../2026-12-04-drag-shell-files/tasks.md)、跨进程接收和取消。
- [x] 3.4 [桌面级联注册](../2026-12-04-register-desktop-menu/tasks.md)与宿主动作，包括[新建便签](../2026-12-04-add-desktop-note-verb/tasks.md)。
- [x] 3.5 正式 AOT、构建和严格规格校验。
- [x] 3.8 [映射格入站标准 OLE](../2026-12-04-drop-files-into-mapped-fences/tasks.md)及[正常入口的来宾 Explorer 鼠标拖入](../2026-12-04-verify-explorer-drop-into-fence/tasks.md)。Windows Sandbox 22H2 验证映射子目录内的 Ctrl 复制、Shift 移动、原生同名冲突取消和拖动取消，源和目标按 SHA-256 核对。24H2+ 与驻留预算另行验收。

## 2. 实测

Windows 11 x64 22631，.NET SDK 11.0.100。App 与桌面菜单冒烟发布来源 `4031ea2`，CLI 与 OLE 冒烟用共同产品基线 `85135c0`。`dotnet build` 0 警告和 0 错误，`dotnet test --no-build` 通过 41 项。各 `dotnet publish -c Release -r win-x64` 退出 0。

- `tests/smoke/classification.ps1` 从原生 CLI 识别 3 个临时项、规则命中 `report`、排除 1 条、目录归入 `fence-folders`，源文件完整。`python tests/smoke/fence-organization.py <已发布的 DeskKit.exe>` 对自动归类的开/关各复验一次，均产生 6 个真实窗口，排除、目录刷新、重复稳定与原文件哈希通过。
- `tests/smoke/fence-context-menu.ps1 -RequireExtensionLike '*360*' -InspectOnly` 观察到 37 项、真实 `360压缩` 扩展、Windows 属性项、动态子菜单和键盘取消，并保留临时文件及布局。已有属性窗口成功读回见原生右键子案；本次复跑取菜单检查模式。
- `OleFileData.exe` 调用真实 `SHDoDragDrop`，取消返回 `0x40101`、`effect=0`。独立原生进程读到 `CF_HDROP=1`，Unicode 临时完整路径一致且原文件保留。当前会话 `GetCursorPos` 返回错误 5。
- `DesktopMenuSmoke.exe <已发布的 DeskKit.exe>` 在临时应用蜂巢核对 8 个桌面级联动词，验证旧菜单升级和同一会话管道。然后从实际动词命令启动正常空布局便携宿主，冷启动创建一张原生便签，已有实例命令创建第二张，重启恢复两张。用户 Explorer 的 HideIcons 0→0，桌面菜单的真实 HKCU 项 False→False。

## 3. 独立交互验收

- [x] 3.6 [Windows Sandbox 的真实格子到浏览器拖放](../2026-12-04-restore-mounted-fence-hit-testing/tasks.md)。正常便携宿主挂载在来宾 Explorer，Edge 的可信 Drop 事件收到 Unicode 文件名和全部 12 字节；源文件、布局和退出后图标偏好保持一致。来宾为 Windows 11 22H2，24H2+ 未复验。
- [x] 3.7 [Explorer 真实桌面菜单](../2026-12-04-fix-explorer-desktop-menu-cascade/tasks.md)。Windows Sandbox 22H2 实际启用并展开八项级联，鼠标点击新建便签验证已有宿主和冷启动，点击退出恢复图标，关闭后原菜单和源文件保持一致。24H2+ 尚待复验。
