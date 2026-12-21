# 目录到帧
提交 test(perf): isolate watcher and drawing timings in a diagnostic export

在 0bed984 用 git checkout-index --all --prefix=<临时绝对目录>/ 导出，进入副本并新建空标记 .isolated-directory-frame，运行 python -B <案内 instrument.py>。dotnet publish src/DeskKit.App -c Release -r win-x64，SDK 11.0.100 生成 Native AOT，主程序 SHA256 FAB7BE3D2882169E394C30BF1B1B449341922509A353A99F69BA1068443AC050。独立重放五个文件哈希一致，仓库原位运行被拒绝，正式源码无变化。

Windows 22631 执行 python -X utf8 -B tests/smoke/minimal-fence-residency.py --scope host --app <诊断 EXE> --cli <a262f3d 便携 CLI> --default-only --measure-refresh --observe-pixels --rounds 5 --output trace.jsonl，退出 0。[原始数据](trace.jsonl)用 python -B report.py trace.jsonl 重算，40 次操作全部关联单个批次，正常和强杀退出后守护退出 0，图标状态恢复。

单位 ms。操作前至首次排队 0.15～0.46，Timer.Change 后至回调锁内 96.10～122.67（6 次低于 100），再到异步读取器 0.03～0.15，目录枚举至入队 0.12～0.26，窗口调度 0.02～0.16，应用快照至分层提交前 2.20～11.03，至首帧标记 0.05～0.08。首次提交最慢 126.68。提交到完整像素含可能的补图标 6.76～64.79，总上界 123.94～181.44。各阶段最大值来自不同操作。

计时从 Timer.Change 后开始，有输出扰动。下一步用真实跨边界事件验证是否提前拆批。此次未复现旧的 142.83 ms 提交，不归因于特定代码。诊断版不取代发布版证据。
