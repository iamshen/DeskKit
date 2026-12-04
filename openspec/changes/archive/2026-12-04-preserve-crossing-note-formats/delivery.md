# 交付

提交消息：fix: preserve emphasis across note selection styles

## 实际验证

Windows 11 22631，.NET SDK 11.0.100。基线 `831486b` 的 Native AOT 通过 `note-crossing-formats.py --app <基线> --baseline` 实际复现。原正文 `**中文** 重点` 的 UTF-16 `[3,9)` 写成 `**中<mark>文** 重点</mark>`，预览确实显示星号。

在含预览清单和后续搜索更新的 `da63fca` 上，`dotnet publish src/DeskKit.App -c Release -r win-x64 --nologo` 退出 0。EXE 为 7,354,368 B，SHA-256 `D7753370265BCAA880D8981956B518FB56E9FDE6D40976DD14256C001B7F95F4`。用发布 EXE 实际向 Win32 编辑控件与正文系统菜单发送操作，得到以下结果。

- `python -X utf8 -B tests/smoke/note-crossing-formats.py` 验证跨标记退出加粗时高亮为 `**中<mark>文</mark>**<mark> 重点</mark>`，重复命令清除，单次原生撤销恢复前一版。选区进入加粗时颜色可再次改色和清除。预览文本为 `中文 重点`，关闭并从 SQLite 重开后仍一致。退出 0。
- `python -X utf8 -B tests/smoke/note-markdown.py` 与 `python -X utf8 -B tests/smoke/note-preview.py` 通过原有强调、颜色、高亮像素、完整嵌套、长文滚动、列表、MSAA、原生撤销及重开。均退出 0。
- `python -X utf8 -B tests/smoke/note-image-export.py --crossing-highlight` 通过 Windows 保存对话框的取消与成功保存，导出的 Markdown 包含上述源标记及原图链接，附件逐字节一致。既有 `--markdown` 路径同样通过。
- `dotnet test DeskKit.slnx -c Release --nologo` 通过 55 项，包含 UTF-16 范围、字面分隔符和转义范围。退出 0。
