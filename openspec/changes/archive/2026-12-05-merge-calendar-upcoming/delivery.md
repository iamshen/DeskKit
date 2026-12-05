# 交付

提交消息 `perf(calendar): merge sorted upcoming events and todos`。

## 对照环境和口径

基线 `221de96`，Windows 11 22631、.NET SDK 11.0.100、win-x64 Native AOT。本机隔离 `--preview-calendar` 使用正式月历和原生 ListBox，读写独立临时 SQLite 与设置目录。每档四对 ABBA。每轮读回初展开、日期刷新、库中追加近期待办后刷新、正常退出并重新启动后的所有标签。大库 6,000 条日程和 6,000 条有效待办，附两条尾部边界、里程碑和刷新时追加行，最终 12,004 行。小库最终 10 行。夹具从产品 CLI 初始化表，反序写入同刻条目，分别核对日程 ID 序、待办优先级与行序、同刻日程在先、排除已完成和窗口外待办。每轮还采三次重复日期刷新。

同一诊断插桩于 `RefreshUpcoming` 首尾采线程累计分配差及 Stopwatch 包含 SQLite 和 ListBox 更新时间，命令时间额外含跨进程消息、选择日期和布局。先比较纯归并，再加入在同一个标签内格式化时间。原生诊断 EXE SHA-256 依次是基线 `283EF8E7D989F36F5C84A6F25B6A7DCDBCAA68CDD8FAF7436051D8D303660A2D`、纯归并 `44AB5A5780AFFD254193922AF054EBAE3EA79E80AF282CF07CEDA655E8DCB04C`、最终候选 `7E28D140CE5661CC90953F63DACFBB16A988817370D9533A04A8C7BBEA40150C`。诊断插桩仅用于对照发布。

## 结果

最终实现的中位数如下。分配为同一窗口线程一次 RefreshUpcoming 的累计分配，时间为该方法含 SQLite 查询和真实列表框更新的耗时。

| 资料与操作 | 原分配 B | 最终分配 B | 原耗时 ms | 最终耗时 ms |
| --- | ---: | ---: | ---: | ---: |
| 小库初展开 | 19,208 | 17,296 | 1.84 | 1.92 |
| 小库日期刷新 | 11,152 | 9,992 | 2.20 | 2.14 |
| 小库追加后刷新 | 13,256 | 10,256 | 2.26 | 2.40 |
| 小库重开 | 21,312 | 17,560 | 1.93 | 2.13 |
| 大库初展开 | 3,986,712 | 2,809,648 | 691.98 | 710.45 |
| 大库日期刷新 | 3,720,216 | 2,807,512 | 1,674.02 | 1,666.35 |
| 大库追加后刷新 | 3,720,408 | 2,807,624 | 1,777.81 | 1,763.18 |
| 大库重开 | 3,986,904 | 2,809,760 | 698.90 | 702.08 |

纯归并在大库初展开少分配 600,968 B，日期刷新少 336,608 B。最终实现进一步少分配 576,096 B 左右，合计降幅为大库初展开 29.5%、日期刷新 24.5%。四对最终候选的大库初展开耗时增加 0.31、5.82、33.45、13.78 ms，中位表差 +18.47 ms（约 2.7%），日期刷新和追加后刷新中位各减少约 8 和 15 ms，小库首次展开命令中位 5.76→7.41 ms。真实控件仍需重填全量行。采纳归并和直接格式化以降低临时分配。M5 四窗静置预算在父案 4.19 单独验收。[纯归并原始记录](merge-only.jsonl) [最终对照原始记录](final-abba.jsonl)

## 复验

从独立工作树分别在基线与候选源运行 `python <案内 instrument-upcoming.py>`、`dotnet publish src/DeskKit.App -c Release -r win-x64 -o <不同目录>`。将仓库 `tests/smoke` 加入 `PYTHONPATH`，用 `python -X utf8 -B <案内 upcoming-window-probe.py> --baseline <原生基线 EXE> --candidate <原生候选 EXE> --cli <发布 CLI EXE> --pairs 4 --out <新文件>` 复跑诊断，省略 `--baseline` 可验收普通发行版本行为。

`dotnet test DeskKit.slnx -c Release` 退出 0，共 57 项。App 和 CLI 的 `dotnet publish -c Release -r win-x64` 退出 0。恢复临时探针源文件时更新修改时间并重新生成 Native AOT，正式 App 确认为 7,379,968 B、SHA-256 `642A75D90D4679BB95F2F6C78C34ADEA94AB531B31C1DE988BB38EB24C322E3F`，在 ASCII 和 UTF-16 字节中检查探针标记通过。

重放到包含收起清空的 `9b04926` 后，App 重新发布退出 0，产物为 7,379,968 B、SHA-256 `70E87AD5FE6AAB5E23430A695D5A7CC9FEB41134C0CE902F6C5B8CB8D6FE76E7`，再次核对无探针标记。原有 `calendar-upcoming.py`、`calendar-milestone.py`、`calendar-day-change.py --app <App> --cli <CLI>` 退出 0。收起探针读回 12,000→0 行，删除一条后再展开为 11,999 行。组合产物的小库、大库分别读回 10 和 12,004 行，并覆盖正常退出重启。[组合原生窗口记录](combined-window-smoke.jsonl)
