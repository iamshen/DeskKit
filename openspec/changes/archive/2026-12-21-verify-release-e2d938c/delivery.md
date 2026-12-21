# 交付

提交消息 test(release): verify 1.0.15 deployment and mounted fence

## 同源发布

2026-12-21 从 e2d938c、SDK 11.0.100、WiX 4 生成 win-x64 Native AOT。运行 python scripts/package-portable.py --output <ZIP>，再用 python scripts/package-installer.py --portable <ZIP> --version 1.0.15 --output <MSI> --wix <wix.exe>。两个文件均写入主仓库 publish 并复核散列，历史发行件保留。[全部载荷](sha256.txt)

- DeskKit-e2d938c-win-x64-portable.zip，6,579,890 B，SHA-256 908EF893730CFA8D7265095606CD139B442C79D7B916B32AA4B9F96A6CC8514A。
- DeskKit-e2d938c-win-x64.msi，5,431,296 B，SHA-256 366FF568C2FDA0C6397CF6CC7FD85ABC042ACFFD6951FCA003857480DF54A6D6。

tests/smoke/user-installer.ps1 -Msi <MSI> -Portable <ZIP> 行政解包四个原生文件逐字节匹配，检查每用户安装、升级、快捷方式表、内嵌 cabinet 和 SQLite CLI。python -X utf8 -B tests/smoke/portable-package.py <ZIP> 使用临时空布局，正常挂载、托盘、待办、便携目录、守护正常释放、崩溃、损坏快照以及错误所有者验证均通过。两项退出 0。[安装核对](package-check.txt) [便携核对](portable-smoke.txt)

## 实际安装

禁网且禁剪贴板重定向的 Windows Sandbox 22621、96 DPI 单屏中实际安装 MSI，按 1.0.14 相同的 run-installed-desktop-sandbox.ps1 -Rounds 3 -ImageNoteSha256 <App SHA256> 测量。可见四窗为映射格、非空便签、待办及月历，合计工作集覆盖宿主和守护。关闭来宾前将记录复制到主机独立目录。[原始六轮](measurements.jsonl) [安装日志](msi-excerpt.txt)

| 轮次 | 便签 | 静置合计 B | 冷启动 ms | 恢复 ms | 退出 |
| --- | --- | ---: | ---: | ---: | --- |
| 1 | 文本 | 25,296,896 | 443.90 | 92.50 | 正常 |
| 1 | PNG | 25,513,984 | 296.56 | 108.92 | 正常 |
| 2 | PNG | 25,632,768 | 302.30 | 69.83 | 强杀 |
| 2 | 文本 | 25,227,264 | 276.03 | 75.95 | 强杀 |
| 3 | 文本 | 25,374,720 | 296.22 | 112.63 | 正常 |
| 3 | PNG | 25,575,424 | 290.15 | 113.10 | 正常 |

每轮均超出 25,000,000 B 上限，差额 227,264～632,768 B。4.19 保持开放。全部冷启动低于 500 ms，守护六轮退出码 0，图标偏好和实际列表均恢复。四种冷暖文件与目录工作进程状态共 24 次通过，72 个文件名、Shell 图标和删除像素上界最大 195.1261 ms。已保存 PNG 重开 278.80 ms 可用，两个色块各 1,360 个命中像素，中心命中便签，退出恢复。24H2+ 和混合 DPI 双屏未覆盖。[图片重开](image-reopen.json)

## 原位升级

独立来宾按 [实际升级入口](run-upgrade.ps1) 与 [探针](verify-upgrade.py) 首装 1.0.14，创建数据后原位安装 1.0.15，验证仅新版本注册、同一快捷方式、原始 PNG、数据库、布局、设置与用户文件一致，待办与便签记录、正常挂载和图标恢复通过。[升级前](before-upgrade.json) [升级后](after-upgrade.json) [退出结果](upgrade-status.txt)

## M2 安全挂载

主机 Windows 11 22631.3296、96 DPI、Progman，正式 ZIP 独立解压，使用 tests/smoke/minimal-fence-residency.py --scope host --app <DeskKit.exe> --cli <deskkit-cli.exe> --rounds 3 --default-only --measure-refresh --output <JSONL>，退出 0。单个 320×450 DIP 映射格、十二个临时源文件，默认冲突检测、静置五秒。三轮均低于 23,000,000 B，仍高于 20,000,000 B 优化目标。冷暖文件、目录增删及 Shell 图标均通过，守护三次退出码 0，原生偏好及源文件完整。[主机原始记录](host-22631.jsonl) [门槛](thresholds.stderr.txt)

| 轮次 | 宿主 B | 守护 B | 合计 B | 可用 ms | 文件名和图标最慢 ms | 删除最慢 ms | 退出与守护确认 ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | --- |
| 1 | 17,854,464 | 3,411,968 | 21,266,432 | 251.54 | 174.4005 | 186.5977 | 正常 43.58 |
| 2 | 17,772,544 | 3,411,968 | 21,184,512 | 254.81 | 190.4543 | 173.7358 | 强杀 40.13 |
| 3 | 17,838,080 | 3,411,968 | 21,250,048 | 246.64 | 188.0058 | 174.1176 | 正常 42.49 |
