## 1. 验收

- [x] 1.1 将桌面新建便签动词接到原生窗口和存储。
- [x] 1.2 验证已启用注册升级、非本安装保留和发布命令转交。
- [x] 1.3 验证真实宿主便签、构建、AOT 与严格规格。

## 实测

Windows 11 x64 22631，SDK 11.0.100，集成基线 `85135c0`。`dotnet build` 0 警告和 0 错误，`dotnet test --no-build` 通过 41 项。`dotnet publish src/DeskKit.App -c Release -r win-x64` 和 `dotnet publish tests/smoke/desktop-menu -c Release -r win-x64` 均退出 0。

- `DesktopMenuSmoke.exe <发布的 DeskKit.exe>` 从私有应用蜂巢核对真实级联注册名、标题和命令，8 个动词均可转交。已启用且路径匹配的旧注册更新成功，关闭、未启用、其他安装及非 DeskKit 所有的注册保持原状态。
- 从蜂巢核对出的 `--desktop-menu-action new-note` 启动具有空布局的临时便携发布包。新进程打开第一张原生便签，已有实例收到第二次命令并打开第二张，退出和重启后恢复两张。便携测试携带发布包的本机 SQLite DLL。原用户菜单键 False→False，Explorer HideIcons 0→0。
- 当前环境未安装或点击实际 HKCU 菜单。Explorer 菜单的交互验收由 M3 父案保留，需在独立桌面启用后点击。
