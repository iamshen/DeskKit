## 1. 交付

- [x] 1.1 避免便签列表的长标题被硬切
- [x] 1.2 从便签入口打开全部便签和回收站，检查长标题、选择态和右边距。

## 主控复核

Release 构建（dotnet build DeskKit.slnx -c Release），App 和 CLI 的 dotnet publish -c Release -r win-x64 公测参数 Native AOT 退出 0，构建 0 警告 0 错误。Windows 沙盒由主控使用 pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration <轮次.wsb> 串行启动。见 docs/scaled-ui.html。系统实际 96 DPI，125% 与 150% 仅在隔离构建中模拟应用布局。未验物理缩放、跨屏、高对比及完整读屏。

便签菜单 → 全部便签，移入回收站后从托盘打开便签回收站。原版两处右边缘硬切，复拍均有省略号且选中行保留。未实测读屏语音。

主控复拍 final 来宾、启动器和残留进程均为 0。
