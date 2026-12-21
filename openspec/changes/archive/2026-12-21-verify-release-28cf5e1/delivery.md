# 1.0.18 安装态验证
提交 test(release): verify 1.0.18 clean install and upgrade after batch fix

主程序和 CLI 基线 28cf5e1。SDK 11.0.100，python -X utf8 -B scripts/package-portable.py --output <ZIP> 发布双 win-x64 Native AOT、训练 SQLite（3949 个函数），scripts/package-installer.py --version 1.0.18 --portable <ZIP> --output <MSI> --wix <WiX4> 成功。ZIP 6,356,007 B、MSI 5,267,456 B，主仓库 publish 复核[散列](sha256.txt)。pwsh -NoProfile -File tests/smoke/user-installer.ps1 -Msi <MSI> -Portable <ZIP> 退出 0，行政解包四项二进制相符，安装元数据、升级、快捷方式、CLI 和 SQLite 通过。

用 [probe.py](../2026-12-21-check-directory-batch-boundary/probe.py) 对 ZIP 中 CLI 测量并运行 [check.py](../2026-12-21-respect-directory-merge-window/check.py) 复核 [cli.csv](cli.csv)。40 组和两个对照通过。

仅主控执行 pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration <release.wsb> -TimeoutSeconds 400。Windows 22621 禁网、禁剪贴板，输入只读，独立空输出。单来宾按 [run.ps1](run.ps1) 完成全新安装、卸载、安装旧版和升级，退出 0。启动器和客户端均已退出。

[六轮原始数据](measurements.jsonl)可用 python -B openspec/changes/archive/2026-12-21-verify-release-28cf5e1/verify.py publish 核对。正常入口非空文件格、待办、月历、文本或图片便签可见，搜索和设置打开后关闭。宿主加守护 24,375,296～24,969,216 B，最小余量 30,784 B。冷启动 252.16～370.53 ms，72 项实际像素最慢 135.6416 ms。正常及强杀恢复 65.42～96.55 ms，守护均退出 0。[图片重开](image-reopen.json) 291.5 ms。

[旧版](before-upgrade.json)至[新版](after-upgrade.json)由 [verify-upgrade.py](verify-upgrade.py) 验证记录、附件、数据库及设置一致，快捷方式和窗口可用。[SQLite](sqlite.txt) 与两套载荷相符。升级后工作集 24,346,624 B，启动 271.27 ms，恢复 94.50 ms。未覆盖长期负载、24H2+ 和混合 DPI 双屏。
