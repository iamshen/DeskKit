## 安装实测
Windows Sandbox 22621，发布包 c8a3ffa，MSI SHA256 为 8E633DA37B592A0870233CB32D75CB4735054B3E204BF7786EEFBB10C9A57434。使用隔离的安装目录和 12 个示例文件。打开非空格子、便签、待办和月历，执行实际搜索和设置开关后静置，采样期间未操纵窗口或进程内存。两次启动都验证真实像素更新和退出恢复。原始结果见 [measurements.jsonl](measurements.jsonl)。

| 退出方式 | 五秒合计 B | 九十秒合计 B | 宿主私有页增加 B | 宿主映像增加 B | 可用 ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| 正常 | 27,193,344 | 27,504,640 | 311,296 | 0 | 369.12 |
| 强杀 | 26,972,160 | 27,766,784 | 307,200 | 487,424 | 269.25 |

两轮守护进程各自稳定。最长像素更新上界 191.44 ms。延长等待未使全功能工作集降至 25,000,000 B。持续增长的私有页值得按定时器与数据库访问对照，现有数据不足以判定来源或长期泄漏。

## 复验
在安装夹具使用 run-installed-desktop-sandbox.ps1 -Rounds 2 -IdleSeries；本轮直接向同一 Python 入口传入 --rounds 2 --idle-series。原始时间序列在 page_samples.idle_5s 至 idle_90s。原始记录另有 combined_visible，工作集取自第五秒但页分类在最后采集，勿混用；提交的探针直接复用第五秒样本使两者一致。检查 Python 语法及 git diff --check 通过。仅覆盖当前 MSI 和来宾。

提交 test(perf): measure natural four-window idle residency
