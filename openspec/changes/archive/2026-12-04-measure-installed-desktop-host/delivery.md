# 交付
提交信息：test(perf): 验证真实部署的四窗驻留和图标恢复

## 验收

`85ae037`、.NET SDK 11.0.100、WiX 4.0.6。App、CLI 与守护来自 `python -X utf8 -B scripts/package-portable.py` 的实际 win-x64 Native AOT 发布，用户 MSI 由 `scripts/package-installer.py` 构建，MSI SHA-256 为 `c3299dfdd2cf70da814a922e69a421e3438b609403f591a92d859fa896b68f40`。Windows Sandbox 来宾报告 22621，工作区 2032×1026、96 DPI。`msiexec /i` 返回 0，在 `%LOCALAPPDATA%\Programs\DeskKit` 直接启动无参数的已安装 App。映射格指向 Windows 已知文件夹接口返回的隔离用户桌面，源内有十二个临时文件。真实 `Progman` 挂载与管道读回均通过。

首次可用是从进程创建至格子可见、便签恢复、图标已接管且托盘应答的实测上界。首次静置和四窗采样点各等待 5 秒，记录 Win32 原始宿主与守护工作集。四窗为带实际文件名和 Shell 图标像素的格子、非空便签、非空待办以及展示近期日程的月历，四个窗口全部位于工作区并且互不遮挡。搜索实际查到数据，搜索与设置关闭并销毁后才读四窗工作集。第二、三轮分别重建应用配置和缓存，在同一来宾会话内重新启动。原始读数、坐标、恢复状态和像素哈希见 [JSONL](measurements-85ae037.jsonl)。

| 轮次 | 首次可用（ms） | 首次静置合计（B） | 四窗静置合计（B） | 退出 | 恢复观察上界（ms） |
| --- | ---: | ---: | ---: | --- | ---: |
| 1 | 416.17 | 21,893,120 | 27,942,912 | 正常 | 54.05 |
| 2 | 189.99 | 21,561,344 | 27,648,000 | 强杀 | 65.66 |
| 3 | 252.37 | 21,561,344 | 27,361,280 | 正常 | 88.10 |

三轮均由 Windows Shell 偏好及 Explorer 的 `SHELLDLL_DefView/SysListView32` 双读确认可见、接管后隐藏、退出后恢复可见。两次正常退出宿主返回 0，强杀宿主返回 1，守护三次均返回 0，恢复快照均已删除。恢复时间从提交正常退出或终止请求到守护退出并观察到两项恢复为止。沙盒四窗工作集仍高于 25 MB。主机安全挂载组合的超限读数继续保存在[活动父案](../../2026-12-04-release-host-idle-resources/tasks.md)，两套测量独立报告。

## f5b3f6e 同口径复测

使用 .NET SDK 11.0.100 发布 win-x64 Native AOT App、CLI 和原生守护，WiX 4.0.6 构建 MSI 1.0.2，两次打包命令退出码均为 0。MSI SHA-256 为 `09405820a5bceae8f265852793b74517ea70a7b3b063da8e6e8aa9d476acae79`，同轮便携 ZIP SHA-256 为 `38a9f96541628753d9357f2888ae8adfb5793ffc1063cfb350b4ee7bd808f1bf`。使用 Windows Sandbox 22621 单屏 96 DPI，真实安装后无参数启动，默认启用冲突检测，重定向桌面十二个文件。原首次可用、两次 5 秒静置以及正常、强杀、正常退出顺序保留。四窗处于同一可见工作区并互不遮挡。托盘打开搜索、实际查到结果，关闭搜索和设置后才读取四窗工作集。

| 轮次 | 首次可用 / ms | 首次静置 / B | 四窗静置 / B | 67a86dd 四窗 / B | 四窗对照差 / B | 退出恢复 / ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 337.90 | 21,913,600 | 28,073,984 | 28,160,000 | −86,016 | 88.41 |
| 2 | 238.73 | 21,553,152 | 27,668,480 | 27,496,448 | +172,032 | 63.15 |
| 3 | 246.72 | 21,573,632 | 27,836,416 | 27,344,896 | +491,520 | 83.63 |

[当前原始记录](measurements-f5b3f6e.jsonl)与[67a86dd 原始基线](measurements-1278731.jsonl)均保留逐轮合计与进程分项。当前四窗每轮仍超出 25,000,000 B。轮次比较跨独立来宾会话，反映整套构建和环境的合并差异。常规入口首次可用均在 500 ms 内。原生 Explorer 图标偏好与实际列表逐轮从显示到隐藏再恢复，实际守护退出均为 0，恢复快照清除。

四窗工作集读取后，在同一已安装宿主打开的映射格添加、删除实文件和实目录。先等待图标工作进程退休，校准实际稳定像素。文件夹参考与文件参考需显著不同，完整图标计算要求实际图案和名称都匹配已校准的像素。运行时从截图记录名称、完整图标及删除恢复至种子像素的观测上界。冷、热在增删请求前都读回图标工作进程状态。三轮中名称出现／删除上界为 126.61–165.73 ms，校准图标出现上界 127.18–165.73 ms。所有时限来自正常安装进程的窗口像素。

## 64f6568 发布 MSI 复测

使用实际发布的 `publish/DeskKit-64f6568-win-x64.msi`，5,369,856 B，SHA-256 `710b1f02de25e2a3c8825f15cbc8cae00494968de6f7d746fa37bf0e0c03ac11`。隔离来宾 Windows 11 22621.3296，单屏 96 DPI。`msiexec /i /qn /norestart` 返回 0，已安装 App SHA-256 为 `d8c6ae896f4530c1f9b3e66989cab70b29e354b7bccedda686108e47e839f219`。三轮均从安装目录以无参数启动，使用同一已重定向桌面上的十二个文件，每轮重建应用的数据和缓存，按相同的五秒静置口径收集窗口和内存。

| 轮次 | 首次可用 / ms | 首次静置 / B | 四窗静置 / B | 文件名出现及删除上界 / ms | 完整 Shell 图标上界 / ms | 退出 | 恢复上界 / ms |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| 1 | 361.63 | 21,843,968 | 27,815,936 | 135.11 | 135.11 | 正常 | 96.70 |
| 2 | 244.65 | 21,524,480 | 27,181,056 | 135.66 | 135.66 | 强杀 | 69.97 |
| 3 | 237.32 | 21,553,152 | 27,705,344 | 135.45 | 135.45 | 正常 | 84.95 |

文件、目录各覆盖冷／热图标工作进程，12 组增删均读回校准像素并通过 200 ms。三轮均通过图标实际列表及原生偏好的恢复双读，守护返回 0，恢复快照清除。首次可用低于 500 ms，四窗仍超过 25,000,000 B。[三轮原始记录](measurements-64f6568.jsonl)

同一安装来宾在三轮结束后，另以正常入口恢复一张临时便签。SendInput 点击前后确认指针命中便签自己的原生 EDIT 302，但在默认嵌入层，前台保持 Progman，前台和便签线程的 GetGUIThreadInfo 均仍报告焦点为 Explorer 的 SysListView32。无 EDIT 焦点时停止键入。切换同一便签 HWND 到独立置顶，原 EDIT 得焦，SendInput 实际键入 `z`，关闭宿主后 SQLite 读回追加字符。物理命中正确、编辑控件和保存均可用，差异集中在嵌入层的焦点交接。[焦点原始状态](note-focus-64f6568.json)

## 复现

用干净 Windows Sandbox，将包含 `DeskKit-x64.msi`、可运行的 Python x64 及其标准库的主机目录只读映射至 `C:\fixture`，另将新建的输出目录可写映射至 `C:\results`。在 `C:\fixture\tests` 放入 `tests/smoke` 中的 `installed-desktop-performance.py`、`mounted-host-performance.py`、`fence-refresh.py`、`calendar_window.py`。将同目录 `run-installed-desktop-sandbox.ps1` 放在输入根，配置沙盒登录命令 `powershell -NoProfile -ExecutionPolicy Bypass -File C:\fixture\run-installed-desktop-sandbox.ps1`。来宾依次安装、运行探针并关闭，输出状态、安装日志和 JSONL。

追加焦点诊断时，把 `installed-note-focus-sandbox.py`、`note-explorer-drop-sandbox.py`、`portable_fixture.py` 与其余探针一同放在 `C:\fixture\tests\smoke`。在同一来宾内先运行 `installed-desktop-performance.py --output C:\results\measurements.jsonl --rounds 3`，关机前运行 `python -X utf8 -B C:\fixture\tests\smoke\installed-note-focus-sandbox.py --output C:\results\focus.json`。该诊断收集两层的行为，进程返回 0 表示证据已写出。
