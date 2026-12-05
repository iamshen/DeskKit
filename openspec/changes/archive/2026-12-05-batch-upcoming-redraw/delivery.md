在 Windows 11 22631 用同源 win-x64 Native AOT 真实月历窗口对照；基线是含有序归并与收起清空的版本。每次重新建库，读取全部标签，包括同刻排序、里程碑、追加及重启。计时从跨进程发送原生窗口命令至返回。干净 ABBA 的每来源 6,000 行夹具，日期刷新从 1,599.96 / 1,615.83 ms 降至 261.85 / 250.83 ms，追加后的刷新从 1,600.93 / 1,620.34 ms 降至 255.53 / 252.80 ms；首次展开分别为基线 683.45 / 681.91 ms、候选 687.93 / 685.95 ms。小库日期刷新基线 4.54 / 4.90 ms、候选 3.51 / 3.34 ms。quiet.jsonl 为独占计时，comparison.jsonl 为与图片诊断部分重叠的首批，对照方向一致。

实际控件的标题更新后像素哈希由 68a6d74a36bdbf789a1af7a3819c8ea5f99d9c4a6246662249816e408f6c9fa1 变成 79e36dcee8ba33b03a5d1cc535ed92b13b5e6f22c614faab5756ab3338103e70。验证所有行、可见性、收起后清空、键盘焦点。App 和 CLI AOT 发布成功，Release 测试 57/57。

复跑时以仓库为工作目录，将 tests/smoke 加入 PYTHONPATH，使用 python -X utf8 -B compare-redraw.py <基线App> <候选App> <CLI> <新JSONL>；像素对照使用 verify-pixels.py <候选App> <CLI>。本案测量界面刷新，未测四窗内存。
