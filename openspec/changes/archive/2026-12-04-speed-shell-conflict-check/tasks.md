- [x] 真实启动与模块冲突识别。

同一 Windows 11 22631 会话，Explorer 有 411 个模块。原 Process.Modules 枚举单独测得 119.3～146.6 ms。两份 win-x64 Native AOT 包以 5b22151 为基线，均使用全新便携目录和零格子布局。portable-startup.py 原实现三次首次托盘响应 213.5 / 217.5 / 211.2 ms，便签恢复 200.4 / 196.2 / 195.8 ms；模块快照实现首次 89.3 / 89.1 / 87.4 ms，恢复 80.8 / 109.7 / 80.6 ms。此前 2884.7 ms 的孤立样本原因未确认。

python -B -X utf8 tests/smoke/shell-module-snapshot.py 在测试进程内加载两个同名测试 DLL，验证不存在、厂商不匹配、Stardock 厂商命中与卸载后消失四种情况。实际 Explorer 始终只读。最终全功能布局另验。
