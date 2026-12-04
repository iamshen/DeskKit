# 交付
提交信息：test(perf): 实测最小文件格部署的工作集

## 实测

实际安装使用原生 x64 MSI 产物 `1278731`，SHA-256 为 `42ADAD1C0C4FD6E88191CFBDE11F7934445F611F90C188536A11FCF2F358D767`。`1278731` 至本案初始基线 `44eb3f4` 之间仅更新安装器脚本，原生 App、CLI、守护的产品源码一致。主机使用同包管理安装解包后的原生二进制。App 7,295,488 B，CLI 5,080,576 B，Guard 7,168 B。单次安装后在 Windows Sandbox 22621 的实际 Explorer 会话测六轮，主机为 Windows 11 22631 的安全挂载普通宿主，均为 x64、96 DPI。既有预览与守护的对照已排除缺少稳定收益的 COM/窗口合成路径，沿用原预算字节口径和实际守护，不裁剪工作集。

保留一个 320×450 DIP、含十二个临时文本文件的映射格，不预置便签、待办、日历或 SQLite 库。来宾映射已重定向的用户桌面，正常启动同时接管实际原生图标。主机在临时便携目录使用安全接管夹具。两套均在窗口、托盘、守护就绪后静置 5 秒，采宿主与守护原始工作集之和，再用外部只读页分类、文字与图标像素、实际 IPC 检查。设置开关按开关、关开、开关交替，默认开启。第一和第三对正常退出，第二对在守护握手后强杀宿主。

| 环境 | 对 | 默认开启合计 / B | 关闭扫描合计 / B | 配对差 / B | 默认可用 / ms |
| --- | ---: | ---: | ---: | ---: | ---: |
| 实际安装 22621 | 1 | 18,182,144 | 17,711,104 | 471,040 | 291.22 |
| 实际安装 22621 | 2 | 17,866,752 | 17,629,184 | 237,568 | 228.56 |
| 实际安装 22621 | 3 | 17,846,272 | 17,657,856 | 188,416 | 232.49 |
| 主机安全挂载 22631 | 1 | 23,822,336 | 23,031,808 | 790,528 | 313.09 |
| 主机安全挂载 22631 | 2 | 23,810,048 | 23,052,288 | 757,760 | 276.68 |
| 主机安全挂载 22631 | 3 | 23,932,928 | 23,175,168 | 757,760 | 232.02 |

来宾三轮默认实际安装均低于 20,000,000 B。主机安全挂载开启扫描的私有页配对增加 729,088 / 712,704 / 700,416 B，映像页各增加 57,344 B。来宾私有页增加 196,608 / 212,992 / 180,224 B。首轮来宾守护较后续多驻留 225,280 B，单列保留。宿主扫描启动成本以对照反映，开关仍保留默认启用。主机安全挂载和多窗组合的预算继续开放。

来宾每轮都从 Explorer 的原生图标显示偏好和可见列表开始，接管后偏好隐藏且列表隐藏。六轮退出后均恢复偏好和列表、删除恢复快照、守护退出码为 0，检测恢复 38.16–63.31 ms。两环境格子均验证 Shell 图标和文件标签可见，所有轮次实际命名管道报告 `Progman` 且底层宿主可用。

原始输出见 [Windows Sandbox](measurements-installed-1278731.jsonl) 和 [Windows 11 主机](measurements-host-1278731.jsonl)，保留各次宿主和守护、映像/映射/私有页、模块大小、像素散列、恢复耗时和系统 build。

## 复跑

主机以管理员 MSI 解包或正式 AOT 发布获得同目录的 App、CLI、守护和 DLL。运行：

    python -X utf8 -B tests/smoke/minimal-fence-residency.py --scope host --app <DeskKit.exe> --cli <deskkit-cli.exe> --output <新文件.jsonl>

来宾如 [正式安装测量脚本](../../../../tests/smoke/run-installed-desktop-sandbox.ps1) 配置禁网 Windows Sandbox，把同包 MSI、嵌入式 Python、`run-minimal-fence-sandbox.ps1` 和 `minimal-fence-residency.py`、`installed-desktop-performance.py`、`mounted-host-performance.py`、`calendar_window.py`、`fence-refresh.py`、`working_set_pages.py` 放入只读夹具，其中 Python 和冒烟脚本分别位于 `python`、`tests`。映射一个可写结果目录，在 `LogonCommand` 调用 `powershell -NoProfile -ExecutionPolicy Bypass -File C:\fixture\run-minimal-fence-sandbox.ps1`。脚本验明隔离账号，静默安装，输出状态和原始数据后关闭来宾。实际来宾状态为 `PASS minimal real deployment, conflict scan crossover, normal and forced recovery`。
