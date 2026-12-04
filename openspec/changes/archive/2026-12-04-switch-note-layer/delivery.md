## Commit

- `feat(widgets): 切换桌面便签层级`

## Evidence

- Windows 11 22631 x64，.NET SDK 11.0.100，App 与 CLI 实际通过 `dotnet publish -c Release -r win-x64`。
- `python -X utf8 -B tests/smoke/note-layer.py` 由正常 SKU 运行便携副本，预置零格子布局以保持 Explorer 图标状态。两个真实便签分别嵌于 Explorer 图标层下和处于原生置顶层，逐次读回父 HWND、原生 Z-order、PMv2 上下文、原窗口/控件句柄、正文、位置与不透明度，正常退出重启后仍独立。
- `note-rollup.py`、`note-opacity.py`、`note-image-export.py` 与 `note-recycle.py` 通过原生预览回归。
- 最新重放基线复验 `quick-search.py --mounted`，确认实挂载宿主注册 Alt+X、从快捷搜索重新打开 Explorer 子窗口。独立 AOT 的 `DesktopMenuSmoke.exe` 在私有注册表蜂巢中验证冷启动新建、常驻进程第二张和重启恢复。OpenSpec strict 73 项通过。
- 本机无法读取物理指针，窗口层级与编辑验证通过原生 Win32 消息和读回完成。24H2+ 的物理 Win+D、实际跨 DPI 与副屏绑定留给 M4 实机验收。
