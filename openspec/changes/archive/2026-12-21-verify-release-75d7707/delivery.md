# 1.0.19 正式包
提交 test(release): validate 1.0.19 widget sync, reminders and installed upgrade

源码 75d7707，SDK 11.0.100，python -X utf8 -B scripts/package-portable.py --output <ZIP>，双 Native AOT win-x64、SQLite 3949 函数训练。python -X utf8 -B scripts/package-installer.py --version 1.0.19 --portable <ZIP> --output <MSI> --wix <WiX4>。pwsh -NoProfile -File tests/smoke/user-installer.ps1 -Msi <MSI> -Portable <ZIP> 退出 0，行政解包四项一致，安装元数据、升级、快捷方式和 CLI 通过。ZIP 6,357,222 B、MSI 5,271,552 B，主工作树 publish [散列](sha256.txt)。

## 便携包 Windows 22631

解压后用 python -X utf8 -B 执行以下 tests/smoke 下脚本，全部退出 0。临时零格子正常入口，未触碰真实桌面设置。

- rule-presets.py <DeskKit.exe>，预置追加、去重、取消、保存和同包 CLI 分类。quick-search.py --published-app <DeskKit.exe> --mounted --everything，热键注册、消息唤起、命中及有效空结果通过。[合并窗口检测](../2026-12-21-respect-directory-merge-window/check.py)对同包 CLI [40 组和两个对照](cli.csv)通过。
- widget-sync-live.py --mounted --package <解包目录>，同包 CLI 创建数据，发送端用预览发布快照，正常接收端便签、待办、日历、搜索更新，编辑草稿、WAL 读者、并发写入及恢复通过。缺少 EXE 的目录退出 2。未复跑外部双机传输。
- reminder-source-wake.py --app <DeskKit.exe> --cli <deskkit-cli.exe> --output wake.json。[普通日程、外部待办、同长度同修改时间换库、WAL](wake.json)分别在到期后 1624.56、3624.91、2620.85、2622.62 ms 投递窗口，均在下一轮询周期内。验证投递回执。

## 安装态 Windows 22621

主控运行 pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration <release.wsb> -TimeoutSeconds 400，禁网、禁剪贴板，输入只读、输出独立空目录，同一来宾 [run.ps1](run.ps1) 全新安装、卸载和从 1.0.18 升级。退出 0，客户端及启动器均为零。

[六轮原始数据](measurements.jsonl)中非空格子、便签、月历、待办可见，搜索和设置开后关闭。宿主加守护 23,941,120～24,256,512 B，冷启动 242.59～355.55 ms，72 项实际像素最慢 165.3011 ms，四次正常两次强杀恢复 60.48～99.06 ms，守护退出码全为 0。[图片重开](image-reopen.json) 290.33 ms。[旧版](before-upgrade.json)与[升级后](after-upgrade.json)数据、记录及附件一致，升级后 24,244,224 B、249.94 ms、恢复 74.12 ms。[原生库](sqlite.txt)与相应包相符。未覆盖 24H2+、跨屏或长期压力。

复核命令 python -B openspec/changes/archive/2026-12-21-verify-release-75d7707/verify.py publish。
