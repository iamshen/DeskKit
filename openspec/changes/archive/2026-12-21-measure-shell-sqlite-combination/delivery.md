# 组合对照

提交消息：test(perf): measure SQLite residency with scoped Shell queries

## Windows Sandbox 22621 实装

固定 Shell 短绑定候选，按装机顺序记录。四窗含非空格子、便签、待办、月历，静置合计包含守护。

| SQLite | 宿主 B | 守护 B | 合计 B | 关闭文件菜单后 B | 启动 ms | 恢复 ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| NuGet | 23527424 | 2428928 | 25956352 | 35504128 | 393.60 | 72.85 |
| /O1 | 22708224 | 2260992 | 24969216 | 34742272 | 281.01 | 91.90 |
| /O1 | 23150592 | 2260992 | 25411584 | 34971648 | 281.95 | 70.50 |
| NuGet | 23457792 | 2260992 | 25718784 | 35590144 | 295.65 | 65.62 |

两对 SQLite 映像均从 1,277,952 降到 970,752 B。反序时守护相同，合计减少 307,200 B，仍超 411,584 B。首对守护本身相差 167,936 B。菜单后两次仍超 34 MB。维持官方依赖，4.19 待验。48 项新增、移除和图标像素上界最大 135.8621 ms。首对正常退出，次对强杀，均恢复 Explorer 图标偏好与列表，守护退出码 0。

## 复现

使用 2026-12-05-scope-shell-query-lifetime 的实验 ZIP 和测量脚本，按 probes.txt 对照哈希。用 2026-12-05-evaluate-native-sqlite-size 的 make-candidate-zip.py 传入该 ZIP、resourced-o1 的 e_sqlite3.dll、新 ZIP。脚本逐项核对仅 SQLite 不同。使用 scripts/package-installer.py --version 1.0.15 --portable 指定新 ZIP，配套 WiX 4 构建。将两 MSI、payloads.json、run.ps1、tests 只读映射到来宾 C:\fixture，Python 映射到 C:\python，空输出映射到 C:\results，禁用网络和剪贴板，执行 run.ps1 -Pairs 2。重建时按实际包更新 MSI 哈希。探针核对安装后所有二进制。此实验早于月历与格外文件集成。

[原始记录](measurements.jsonl) · [载荷](payloads.json) · [运行结果](status.txt)
