# 1.0.17 发布预算复核
提交 test(release): verify 1.0.17 installed budgets and recovery per trial

从仓库根运行 python -B openspec/changes/archive/2026-12-21-verify-installed-release-budget/verify.py publish。归档前使用活动案路径和主工作树 publish。退出 0。核对 a262f3d 的 MSI、ZIP 哈希以及 ZIP 中 DeskKit.exe 与六轮安装态记录的一致性。[原始发布及安装过程](../2026-12-21-build-profiled-sqlite/delivery.md)和[六轮数据](../2026-12-21-build-profiled-sqlite/measurements.jsonl)。

Windows 22621 安装态，搜索和设置打开后关闭，非空文件格、便签、待办及月历可见，文本与图片各三轮。工作集合计 24,084,480～24,461,312 B，首次可用 239.06～346.43 ms，72 项可见观测均在 200 ms 内。两次强杀和四次正常退出恢复 59.73～98.04 ms，图标偏好与可见状态恢复，守护退出码 0。未重新启动来宾。结论仅适用于上述场景，不涵盖 24H2+、双屏、第三方菜单扩展加载后或长期压力。[22631 最小映射格的单次超限及复测](../2026-12-21-trace-warm-folder-latency/delivery.md)单独保留。
