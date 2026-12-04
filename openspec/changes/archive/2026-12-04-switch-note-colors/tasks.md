## 1. 验收

- [x] 1.1 接入原生标题栏按钮和六色保存。
- [x] 1.2 从 Native AOT 复验真实像素、MSAA、单张作用范围和重启。
- [x] 1.3 构建、测试、严格规格与回收站回归。

## 实测

Windows 11 x64 22631，96 DPI，.NET SDK 11.0.100，产品基线 `4782c2d`。`dotnet build` 0 警告、0 错误；`dotnet test --no-build` 通过 41 项；`dotnet publish src/DeskKit.App -c Release -r win-x64` 退出 0。

- `powershell.exe -NoProfile -File tests/smoke/note-windows.ps1` 实测原生按钮、MSAA 当前配色名和六组标题及正文背景像素。第六组回到第一组，第二张便签保持默认。关闭和重启后第一张仍为薄荷绿，另一张仍为默认。正文、两张便签位置、图片粘贴和 WIC 像素全部通过。实机使用当前系统浅色主题，未切换用户主题设置。
- `python -X utf8 -B tests/smoke/note-recycle.py` 验证系统菜单回收、未保存正文冲刷、重启及同一行恢复。
- `python -X utf8 -B tests/smoke/note-image-export.py` 验证放大视图的另存按钮、原生对话框取消及 1024×480 原图字节一致。
