## 1. 交付

- [x] 1.1 调整短文、长文和时间的阅读顺序。
- [x] 1.2 构建并从实际入口核对有声与静音、长文首尾和关闭操作。

## 主控复核

- dotnet build DeskKit.slnx -c Release 退出 0，0 警告、0 错误。dotnet publish 分别构建 src/DeskKit.App 与 src/DeskKit.Cli，使用 -c Release -r win-x64 -p:DeskKitBeta=true -p:Version=1.0.22-beta.1 -p:FileVersion=1.0.2201.0，Native AOT 均退出 0。
- pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration 分别运行 after.wsb、final.wsb、approved.wsb。主机均退出 0，残留进程均为 0。来宾依次为 0、2、0。中间轮次的文件选择器未能稳定导出，改用隔离目录预置的两份 JSON，经原生文件名控件打开，最后一轮通过。
- 通过命令行在独立数据库创建有声及静音待办、日程、长任务和同批两项到期场景。六次复制后 Unicode 文本格式可用，点击知道了后每次均记录 ack True。长文改为常规字重后复验首尾，三个档位末行均可达。未核听声音，未重测回执去重。
- [实拍对照](../../../../docs/interiors.html) 使用 Windows 11 沙盒浅色 96 DPI。125% 与 150% 只模拟设置与提醒的应用布局。真实高 DPI、完整读屏及高对比未验。
