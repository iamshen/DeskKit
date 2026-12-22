## 1. 统一提醒弹窗

- [x] 1.1 完成统一原生布局、实际折行测量、提示音和原投递逻辑复核。
- [x] 1.2 Release 构建并记录结果。
- [ ] 1.3 从隔离数据的实际提醒入口实拍有声和静音的待办、日程，核对长文滚动、复制和确认及回执。记录 100%、125%、150% 与高对比覆盖。
- [ ] 1.4 复核并同步规格，归档本提案。

## 完成记录

- 2026-12-22，基线 08a82b2。对照 docs/images/dialog-audit/after 下已有静音、有声及长文截图，原两类提醒布局统一。
- openspec validate 2026-12-22-polish-reminders --strict 退出 0，dotnet build src/DeskKit.App -c Release --no-restore 退出 0，0 警告、0 错误。
- 主控实拍进度见下方。

## 主控复核

Release 构建（dotnet build DeskKit.slnx -c Release），App 和 CLI 的 dotnet publish -c Release -r win-x64 公测参数 Native AOT 退出 0，构建 0 警告 0 错误。Windows 沙盒由主控使用 pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration <轮次.wsb> 串行启动。见 docs/scaled-ui.html。系统实际 96 DPI，125% 与 150% 仅在隔离构建中模拟应用布局。未验物理缩放、跨屏、高对比及完整读屏。

两档模拟中分别触发静音及有声待办、日程、长待办，核对时间和正文、七行上限及滚动后的末行。五种场景均可复制，点击确定后各读取一条回执。系统声音仅核对调用，未核听。 official 轮次的原始程序执行相同五组，复制后均存在 Unicode 文本，五份独立数据库分别读取到一条回执。未通过实际系统缩放验收。

主控复拍 final 来宾、启动器和残留进程均为 0。
