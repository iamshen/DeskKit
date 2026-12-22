- [x] 1.1 调整标签关联、Tab 顺序和同一行布局。
- [x] 1.2 Release 构建，扩充导航冒烟并验证源码。
- [x] 1.3 Native AOT 发布，隔离环境执行导航冒烟、检查截图及未覆盖条件。

在隔离工作树运行 `openspec validate 2026-12-22-align-settings-ui --strict` 返回 0；`dotnet build src/DeskKit.App -c Release --nologo` 成功，0 警告、0 错误，7.93 秒。扩充的 settings-navigation.py 通过 Python compile 源码检查；尚需 Windows UI 冒烟。

初审：主控提供本次改动前 96 DPI 下应用浅色、深色设置的六页实拍，共 12 张。默认字段、标题、按钮和下拉框的可见文字都未见截断；两组均采用相同的系统原生设置配色。此次审计未覆盖高对比度、窄工作区、125/150% 或多屏 DPI。同步 PRD §3.5 四个顶层页及常用下两子页，与正式规格及界面一致。最终截图、异常状态和 Tab/MSAA 仍待隔离环境验证。

### 集成复验

Windows x64，.NET 11.0.100。以本案严格校验、Release 构建和测试、应用 Native AOT 发布为基线。

- `openspec validate 2026-12-22-align-settings-ui --strict`、`dotnet build DeskKit.slnx -c Release`、`dotnet test DeskKit.slnx -c Release --no-build`、`dotnet publish src/DeskKit.App -c Release -r win-x64` 均退出 0。构建 0 警告，Core 73/73，Engine 1/1。
- settings-navigation.py 退出 0，核对数据目录 MSAA 名称、外观页 Tab 顺序、无效规则状态、切页草稿及保存取消。
- 通过 scripts/run-sandbox.ps1 串行验收，使用隔离数据。截图为 96 DPI。来宾缩放范围仅 100%，未验证 125%、150% 和实际跨屏。
