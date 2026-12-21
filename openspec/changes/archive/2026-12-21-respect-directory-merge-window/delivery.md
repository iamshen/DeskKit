# 防止提前拆批
提交 fix(shell): enforce the directory merge deadline on early timer callbacks

SDK 11.0.100，Windows 22631。dotnet publish src/DeskKit.Cli 和 src/DeskKit.App 分别加 -c Release -r win-x64，均退出 0，无警告。dotnet test tests/DeskKit.Core.Tests 和 tests/DeskKit.Engine.Tests 加 -c Release，分别 56/56、1/1 通过。pwsh -NoProfile -File tests/smoke/directory-catalog.ps1 退出 0，两根突发 105 ms、无重复更新、改名删除及目录缺失均符合预期。

python -B openspec/changes/archive/2026-12-21-check-directory-batch-boundary/probe.py <本轮原生 CLI> 生成 [results.csv](results.csv)，python -B check.py results.csv 退出 0。40 组两次创建均在 100 ms 内完成，全部仅一份完整快照。50 ms 合并及 150 ms 分批对照通过，42 组首次观测 102.6698～115.621 ms。相同检查对 1.0.17 旧数据第 31 行退出 1。

python -B tests/smoke/minimal-fence-residency.py --scope host --app <本轮 App> --cli <本轮 CLI> --default-only --measure-refresh --rounds 3 --output host.jsonl 退出 0。[哈希与原始证据](host.jsonl)。宿主与守护合计 21,319,680 / 21,299,200 / 21,196,800 B。首次可用 211.90 / 196.89 / 199.09 ms。最慢像素 133.3658 / 133.4144 / 134.4098 ms。正常、强杀、正常后守护退出均为 0，原生设置保持。不能由此归因历史 206.0849 ms，正式打包和四窗复测另验。
