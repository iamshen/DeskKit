# 1.0.20 正式包复验
提交 test(release): verify 1.0.20 icon reuse, desktop recovery and upgrade

源码 65af04c，SDK 11.0.100。python -X utf8 -B scripts/package-portable.py --output <ZIP> 双 win-x64 Native AOT、SQLite 3949 个函数训练，python -X utf8 -B scripts/package-installer.py --version 1.0.20 --portable <ZIP> --output <MSI> --wix <WiX4>。pwsh -NoProfile -File tests/smoke/user-installer.ps1 -Msi <MSI> -Portable <ZIP> 退出 0，行政解包四项一致，安装元数据、升级和 CLI 通过。主仓库 publish 复核 [散列](sha256.txt)，ZIP 6,361,609 B、MSI 5,267,456 B。

## Windows 22631 便携包

以下命令从 tests/smoke 使用 python -B 执行，均退出 0。使用同一 ZIP、临时数据和隔离布局。

- fence-smooth-scroll.py <EXE> 预览正滚启动读取进程，退出后回滚恢复相同像素，采样无新进程。4 个不同帧、悬停、半行命中及底部边界通过。容量和失效见 [LRU 子案](../2026-12-21-bound-fence-icon-lru/delivery.md)。
- minimal-fence-residency.py --scope host --app <EXE> --cli <CLI> --default-only --measure-refresh --rounds 3 --output host.jsonl。安全挂载不接管原生图标。[单格三轮](host.jsonl) 5 秒宿主加守护 21,131,264 / 21,114,880 / 21,254,144 B。首次可用 263.95 / 200.01 / 203.14 ms。像素上界最高 186.9423 / 180.2338 / 198.0305 ms。正常、强杀、正常后守护均退出 0。23 MB 门槛通过，20 MB 优化目标未达。历史单次 206.0849 ms 不作已根治结论。
- note-monitor.py --mounted --package <解压目录> 和 note-layer.py --package <解压目录>。真实主屏选择、取消、独立固定、重启、模拟断开设备的主屏夹紧及取消固定通过。Explorer 父层、置顶切换、文字位置和透明度恢复通过。未替代真实副屏、跨 DPI、24H2+、锁屏和热插拔。
- rule-presets.py <EXE> 和 widget-sync-live.py --mounted --package <解压目录>。真实设置分类、同步入站、四窗口刷新、草稿保护与并发恢复通过。[搜索五组](search.txt)以 quick-search.py --published-app <EXE> 加所列参数验证正常宿主、Everything、FTS5、应用、最近文档、超时和缺席。隔离预览和正式入口分列。[目录边界](cli.csv)沿用 [探针](../2026-12-21-check-directory-batch-boundary/probe.py)与 [检查](../2026-12-21-respect-directory-merge-window/check.py)，40 组和对照通过。

## Windows 22621 安装和升级

主控仅一次 pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration <release.wsb> -TimeoutSeconds 400，禁网、禁剪贴板、输入只读、独立空输出。[来宾脚本](run.ps1)完成全新安装、卸载、旧版安装和升级。退出 0，启动器和客户端均为零。

[六轮](measurements.jsonl)非空格子、便签、待办、月历可见，打开关闭搜索与设置，合计 23,879,680～24,821,760 B，冷启动 250.56～435.80 ms，72 项实际像素最慢 165.6823 ms，四次正常及两次强杀恢复 59.87～103.33 ms，守护均退出 0。[图片重开](image-reopen.json) 292.97 ms。[1.0.19](before-upgrade.json)到 [1.0.20](after-upgrade.json) 数据、记录及附件保持，快捷方式一致，[SQLite](sqlite.txt) 与相应包匹配。升级后 24,973,312 B、298.57 ms、恢复 82.26 ms。余量仅 26,688 B，不外推至长时压力和其他硬件。

在根目录运行 python -B openspec/changes/archive/2026-12-21-verify-release-65af04c/verify.py publish 及同路径 verify-host.py publish，退出 0。
