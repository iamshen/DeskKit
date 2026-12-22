## 1. 交付

- [x] 1.1 完成任务对话框、确认文案、更新状态及失败细节调整。
- [x] 1.2 Release 构建 App 与 CLI。
- [x] 1.3 实拍相关入口，核对图标、焦点、取消、详情、布局及缩放覆盖。
- [x] 1.4 同步规格，归档提案。

## 实施记录

- 基线 640fc1b，openspec validate 2026-12-22-refine-prompt-content --strict 退出 0。
- dotnet build DeskKit.slnx -c Release -v q 退出 0，0 警告、0 错误，git diff --check 退出 0。
- 子任务只做构建与代码复核。

## 主控复核

- dotnet build DeskKit.slnx -c Release 退出 0，0 警告、0 错误。dotnet publish 分别构建 src/DeskKit.App 与 src/DeskKit.Cli，使用 -c Release -r win-x64 -p:DeskKitBeta=true -p:Version=1.0.22-beta.1 -p:FileVersion=1.0.2201.0，Native AOT 均退出 0。
- pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration 分别运行 after.wsb、final.wsb、approved.wsb。主机均退出 0，残留进程均为 0。来宾依次为 0、2、0。中间轮次的文件选择器未能稳定导出，改用隔离目录预置的两份 JSON，经原生文件名控件打开，最后一轮通过。
- 13 组确认、输入与更新对照。解散、取消映射、更新、恢复均只取消，核对默认取消边框。恢复确认与无效备份关闭后设置仍在，更新错误通过 UI Automation 展开后窗口增高 34 px。启动冲突替身退出 10 为预期。升级使用离线样本，未执行升级或恢复。未穷举所有故障或强制触发旧版消息框回退。
- [实拍对照](../../../../docs/interiors.html) 使用 Windows 11 沙盒浅色 96 DPI。125% 与 150% 只模拟设置与提醒的应用布局。真实高 DPI、完整读屏及高对比未验。
