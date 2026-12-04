## 1. 验收

- [x] 1.1 独立便签不透明度入口、持久化和零值恢复路径。
- [x] 1.2 Native AOT 复验真实窗口的 Alpha、取消、独立性与重启。
- [x] 1.3 构建、测试、严格规格及便签相关回归。

## 实测

Windows 11 x64 22631、96 DPI、.NET SDK 11.0.100，产品基线 `c0dd1f2`。`dotnet build` 零警告、零错误，`dotnet test --no-build` 通过 41 项，`dotnet publish src/DeskKit.App -c Release -r win-x64` 退出 0。

- `python -X utf8 -B tests/smoke/note-opacity.py` 使用原生系统菜单打开对话框，读回真实 HWND 的 Win32 Alpha。两张便签初始 95%，第一张改为 37% 后第二张仍为 95%；编辑到 88% 后取消保留 37%。重启恢复两张，第一张设为 0%，从原生快捷搜索明确打开后出现不透明度对话框，可恢复为 100%。SQLite 与 Alpha 一致。
- `tests/smoke/note-windows.ps1`、`note-recycle.py`、`note-image-export.py` 复验六色、MSAA、图片像素、回收站和另存原图均通过。
