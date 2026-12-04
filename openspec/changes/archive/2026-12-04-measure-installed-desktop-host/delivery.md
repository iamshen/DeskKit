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

## 复现

用干净 Windows Sandbox，将包含 `DeskKit-x64.msi`、可运行的 Python x64 及其标准库的主机目录只读映射至 `C:\fixture`，另将新建的输出目录可写映射至 `C:\results`。在 `C:\fixture\tests` 放入 `tests/smoke` 中的 `installed-desktop-performance.py`、`mounted-host-performance.py`、`fence-refresh.py`、`calendar_window.py`。将同目录 `run-installed-desktop-sandbox.ps1` 放在输入根，配置沙盒登录命令 `powershell -NoProfile -ExecutionPolicy Bypass -File C:\fixture\run-installed-desktop-sandbox.ps1`。来宾依次安装、运行探针并关闭，输出状态、安装日志和 JSONL。
