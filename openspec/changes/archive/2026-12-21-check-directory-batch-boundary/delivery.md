# 合并边界
提交 test(shell): reproduce early directory batch split on published CLI

Windows 11 22631，python -B probe.py <1.0.17 便携 deskkit-cli.exe>，SHA256 AA8E5419132D8E822767D6ECDB7D65D815AF8F5038FCBE1631021F7ECFA0AB7D。退出 0 表示完成采集，产品边界未通过。每次使用独立临时目录和 --watch-directory，读完空快照后创建两个子目录，收齐后额外等待 250 ms。仅结束自己启动的监听进程。

[原始数据](results.csv)中 50 ms 对照合并、150 ms 对照拆批。40 次设定间隔 98 ms 均在 100 ms 内完成，两次创建有 39 组只收到一份完整快照。第 31 行第二个目录在 98.8388 ms 内已创建，99.2141 ms 收到的首份快照仅有 a，208.3557 ms 才收到 ab。首次输出已经早于 100 ms，证明窗口提前结束。后者相对第二次创建约 110 ms，不能推断像素超时。与历史单次暖目录慢帧的关联未证实。
