## 1. 桌面待办
- [x] 1.1 实施紧凑布局、菜单与快速添加。
- [x] 1.2 构建、测试、发布并在沙盒验证截图、名称及交互。
## 完成记录
2026-12-22，Windows x64，dotnet build DeskKit.slnx -c Release --no-restore 成功，0 警告 0 错误。dotnet test tests/DeskKit.Core.Tests -c Release --no-build 通过 71/71。dotnet publish src/DeskKit.App -c Release -r win-x64 -p:PublishAot=true --no-restore 退出 0。

pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration artifacts/ui1222/cal12.wsb -TimeoutSeconds 180 退出 0。断网、禁剪贴板，来宾隔离数据。round11 同步通知退出后 6 秒未取得退出码，原因未确定。round12 通过托盘异步退出，分别覆盖先关面板和保留面板两条路径，来宾 PASS，两进程归零。来宾脚本见 evidence/guest.ps1，C:\fixture 下的 after 为便携发布目录、tests 为 tests/smoke、python 为 Python 运行环境。

[任务清单](evidence/light-tasks.png)、[完成项](evidence/dark-check.png)、[窄窗](evidence/light-narrow.png)、[菜单](evidence/light-menu.png)。96 DPI 明暗系统主题下均使用同一透底样式。首行从 y=176 提至 44 px，窄窗为 70 px。todo-desktop-layout.py 通过 340/260/180 宽度、MSAA 名称、菜单命令状态、新建清单、加号提交、长正文及折叠组检查。calendar-desktop-style.py 通过。未实测更高 DPI、真实输入法候选窗。
