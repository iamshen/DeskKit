# 最小映射格的文件夹可见延迟
提交 test(perf): trace mapped fence pixel latency and bound fixture cleanup

Windows 11 22631，a262f3d 正式便携包。原始[第三轮超限](../2026-12-21-build-profiled-sqlite/host-22631.jsonl)在提交时已经用去 142.83 ms，读回完成还需约 63.25 ms。原样保留 200 ms 判定。

运行 python -B tests/smoke/minimal-fence-residency.py --scope host --app <DeskKit.exe> --cli <deskkit-cli.exe> --default-only --measure-refresh --rounds 5 --observe-pixels --output <jsonl>。首次第五轮清理临时 EXE 报 WinError 5，退出 1，仅有[前四轮](observed.jsonl)有效。临时目录经逐文件核验后已清理。加入限时重试后[五轮](observed2.jsonl)退出 0。python -B check-cleanup.py <DeskKit.exe> 从仓库根指定案内脚本，临时及永久锁测试均通过。

对两文件分别运行 python -B phase.py <jsonl>，逐次用 QPC 核对完整图标与删除恢复。72 次操作中文件系统耗时均低于 0.6 ms，PrintWindow 累计最高约 76.25 ms，提交最慢 123.62 ms，完整观测最慢 194.3086 ms。暖目录新增提交 101.71～117.45 ms。原超限样本的提交比此次同类最慢值多 25.38 ms，提交后差值与通常读回相近。无法从旧样本确定提交前延迟的原因。未改变产品或扣除读回。

移除 --observe-pixels 并改 --rounds 3，[原口径复测](plain.jsonl)退出 0。三轮宿主与守护合计 21,143,552 / 21,147,648 / 21,307,392 B，低于 23 MB，仍高于 20 MB 优化目标。冷启动 203.96 / 196.89 / 183.41 ms，像素最慢 181.7122 / 191.9388 / 189.3371 ms。覆盖正常退出与强杀，守护均退出 0。
