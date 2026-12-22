## 1. 交付

- [x] 1.1 统一更新提示的系统主题
- [x] 1.2 从托盘打开检查更新，分别观察断网和新版本确认，取消下载。

## 验收

`dotnet build DeskKit.slnx -c Release` 退出 0，0 警告、0 错误。`dotnet publish src/DeskKit.App -c Release -r win-x64` 公测参数 Native AOT 成功。主控通过 `pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration artifacts/dialogs-1222/after.wsb` 运行，启动器与来宾均为 0，残留进程 0。Windows 沙盒浅色、96 DPI，未验多屏及高 DPI。实拍见 docs/dialog-audit.html。

`dotnet publish src/DeskKit.Cli -c Release -r win-x64` 公测版 1.0.22-beta.1，正式与离线对照 CLI 均退出 0。手动检查断网提示改为警告，空列表仍为信息，模拟新版确认保持默认否。三个窗口复拍都显示系统主题按钮，关闭后句柄均失效。离线副本仅替换首次发布列表读取，未下载、安装。
