## 1. 交付

- [x] 1.1 明确系统提示的层级和操作
- [x] 1.2 打开解散、取消映射、冲突和更新窗口并取消。

## 主控复核

Release 构建（dotnet build DeskKit.slnx -c Release），App 和 CLI 的 dotnet publish -c Release -r win-x64 公测参数 Native AOT 退出 0，构建 0 警告 0 错误。Windows 沙盒由主控使用 pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration <轮次.wsb> 串行启动。见 docs/scaled-ui.html。系统实际 96 DPI，125% 与 150% 仅在隔离构建中模拟应用布局。未验物理缩放、跨屏、高对比及完整读屏。

实拍解散格子、停止映射、启动冲突、便签和待办输入警告及三种更新提示。系统控件在沙盒中均为 96 DPI。确认默认取消，未下载或实际解散。启动替身冲突退出 10，三种更新窗口关闭后均失效。

主控复拍 final 来宾、启动器和残留进程均为 0。
