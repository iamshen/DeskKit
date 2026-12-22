## 1. 交付

- [x] 1.1 核对两档缩放下的窗口布局
- [x] 1.2 核对所有已收集的窗口与对照链接，注明系统缩放限制。

## 主控复核

Release 构建（dotnet build DeskKit.slnx -c Release），App 和 CLI 的 dotnet publish -c Release -r win-x64 公测参数 Native AOT 退出 0，构建 0 警告 0 错误。Windows 沙盒由主控使用 pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration <轮次.wsb> 串行启动。见 docs/scaled-ui.html。系统实际 96 DPI，125% 与 150% 仅在隔离构建中模拟应用布局。未验物理缩放、跨屏、高对比及完整读屏。

52 个界面与状态，两档各 52 对。100% 正式构建另附 30 张。共 238 张 PNG，System.Drawing 全部可解码，页面筛选逻辑核对 30 / 52 / 52 项。 official 轮次的 SHA-256 与正式构建一致。

before 来宾日志有旧待办警告关闭超时，after 来宾退出 2 源于旧是非框拒绝 WM_CLOSE。两处分别改用关闭消息和否命令，final 复拍旧待办和旧格子均关闭，final 与 official 来宾、启动器和残余进程数均为 0。未扩大到全量异常或 Windows 文件选择器。

openspec validate --all --strict 退出 0，139 项通过。两项视觉提案保留硬件和完整输入验收项。
