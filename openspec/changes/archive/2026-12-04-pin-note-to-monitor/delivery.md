## Commit

- `feat(widgets): 固定便签到选定显示器`

## Evidence

- Windows 11 22631 x64 与 .NET SDK 11.0.100，`dotnet publish src/DeskKit.App -c Release -r win-x64` 生成原生 DeskKit.exe。
- `python -X utf8 -B tests/smoke/note-monitor.py` 和 `--mounted` 通过。常规宿主使用独立便携数据和零格子布局，真实嵌入便签打开原生选择对话框；两张便签验证选屏与取消互不影响、重启读回、解除固定、原父窗口继续工作。
- 通过临时 SQLite 缺失设备身份验证重启退回主屏边界、四边工作区约束、位置保存对离线目标的保护、显示拓扑消息重新应用位置。现有单屏环境未更改全局显示设置；实际双屏插拔、重新连接和跨 DPI 仍需实机。
- 便签卷帘/贴边与系统菜单层级回归通过。
