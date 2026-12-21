# 1.0.21 安装与位置恢复
提交 test(release): verify 1.0.21 widget placement and upgrade

源码 7026d0e，SDK 11.0.100。python -X utf8 -B scripts/package-portable.py --output <ZIP> 双 win-x64 Native AOT、SQLite 3949 函数训练。python -X utf8 -B scripts/package-installer.py --version 1.0.21 --portable <ZIP> --output <MSI> --wix <WiX4>。pwsh -NoProfile -File tests/smoke/user-installer.ps1 -Msi <MSI> -Portable <ZIP> 退出 0，行政解包四项一致，安装元数据、升级和 CLI 通过。主仓库 publish 的 [散列](sha256.txt)，ZIP 6,361,878 B、MSI 5,267,456 B。

## 便携包 Windows 22631

使用同一 ZIP、临时数据和隔离布局，以下 python -B tests/smoke/ 下命令均退出 0。

- note-monitor.py --mounted、note-layer.py、widget-panel-window.py 和 widget-panel-window.py --calendar 均加 --package <解压目录>。[实际无参入口](widgets.txt)三类窗口分别验证主屏选择、保存和重启、模拟未连接设备的主屏回退。另测便签父层、置顶、内容、位置和独立透明度。跨 DPI 边界见[150 组模拟几何](../2026-12-21-clamp-widget-physical-bounds/delivery.md)。未覆盖真实双屏、24H2+、锁屏和热插拔。
- minimal-fence-residency.py --scope host --app <EXE> --cli <CLI> --default-only --measure-refresh --rounds 3 --output host.jsonl。安全挂载不接管用户图标。[单格三轮](host.jsonl)五秒宿主加守护 21,172,224 / 21,241,856 / 21,204,992 B，冷启动 211.69 / 198.50 / 194.15 ms，像素最慢 181.3981 / 189.1153 / 189.9294 ms。正常、强杀、正常，守护均退出 0。低于 23 MB 门槛，高于 20 MB 优化目标。
- fence-smooth-scroll.py <EXE> 验证冷滚动读取和原像素复用、四个动画帧和命中。rule-presets.py <EXE> 验证保存与分类。widget-sync-live.py --mounted --package <解压目录> 验证实时入站、草稿保护、WAL、并发恢复。[搜索五组](search.txt)以 quick-search.py --published-app <EXE> 加所列参数验证正常宿主 Everything、FTS5，隔离预览验证应用、最近文档、超时和缺席。[监听边界](cli.csv)沿用 [探针](../2026-12-21-check-directory-batch-boundary/probe.py)和 [检查](../2026-12-21-respect-directory-merge-window/check.py)，40 组和两个对照通过。

## 安装与升级 Windows Sandbox 22621

主控用 pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration <release.wsb> -TimeoutSeconds 400，仅启动一个来宾，禁用网络及剪贴板，只读输入、独立输出。[来宾脚本](run.ps1)与[最终状态](status.txt)确认 PASS，交接复核无残留进程，未保留启动器退出码。

- [六轮安装态](measurements.jsonl)均含非空映射格、文字或图片便签、待办和月历，打开再关闭搜索和设置，静置五秒宿主加守护 23,937,024～24,338,432 B，冷启动 260.10～362.44 ms，72 次像素更新最慢 167.3151 ms。四次正常退出和两次强杀均恢复图标，58.89～90.40 ms，守护退出 0。[PNG 重开](image-reopen.json) 293.12 ms。
- 同一来宾卸载后安装 1.0.20，原位升级至 1.0.21。[升级前](before-upgrade.json)和[升级后](after-upgrade.json)的快捷方式、数据记录和 PNG 通过[校验](verify-upgrade.py)，另见 [SQLite 散列](sqlite.txt)。升级后 24,391,680 B、265.56 ms，恢复 89.83 ms。
- 主仓库根目录执行 python -B openspec/changes/archive/2026-12-21-verify-release-7026d0e/verify.py publish 和同目录 verify-host.py publish，均退出 0。
