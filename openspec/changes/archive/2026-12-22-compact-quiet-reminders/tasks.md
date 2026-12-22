## 1. 交付

- [x] 1.1 收紧静音提醒正文
- [x] 1.2 分别打开有声、静音的待办与日程，另核对长文。

## 验收

`dotnet build DeskKit.slnx -c Release` 退出 0，0 警告、0 错误。`dotnet publish src/DeskKit.App -c Release -r win-x64` 公测参数 Native AOT 成功。主控通过 `pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration artifacts/dialogs-1222/after.wsb` 运行，启动器与来宾均为 0，残留进程 0。Windows 沙盒浅色、96 DPI，未验多屏及高 DPI。实拍见 docs/dialog-audit.html。

最终静音布局由同一启动器运行 lines.wsb，来宾与启动器均为 0，客户端残留 0。待办、日程短文无空滚动条。5、6、7 行完整显示，9 行初始显示 7 行，EM_LINESCROLL 后末行可见。有声窗口仍为系统消息框，未核听音频。
