# 交付
提交信息：perf(reminders): 回避无提醒源数据库的重复查询

## 正式安装对照

Windows Sandbox 22621，用无格子、无小组件窗口的已安装正常宿主。基线是发布 `DeskKit-a54ed82-win-x64.msi`（SHA-256 `afa3ae9f9396470a1e282b3ece5ffde2f9c731f375b470d0c04a0016b0e0772c`）。普通候选是 `e5bfb07` 加本案的 x64 Native AOT MSI（SHA-256 `dfb81f24cfad53030c59959d2353726611b2178320ee1f471e9dcdd2248037a3`）。每臂由正常托盘可用开始，便签臂关闭打开的便签后每 200 ms 原样读取进程计数，持续 32 秒。基线与候选分别使用新的来宾。累计读写来自操作系统进程 I/O 计数，表示逻辑字节。

| 场景 | 基线 | 候选 |
| --- | ---: | ---: |
| 无库 32 秒逻辑读／写 | 0 / 0 B | 0 / 0 B |
| 仅便签首次轮询逻辑读／写 | 8,552 / 139,424 B | 4,268 / 0 B |
| 仅便签稳态每五秒逻辑读／写 | 16,744 / 0 B | 28 / 0 B |
| 仅便签 32 秒逻辑读／写 | 92,272 / 139,424 B | 4,408 / 0 B |
| 仅便签最终工作集 | 16,728,064 B | 16,564,224 B |
| 无库最终工作集 | 10,784,768 B | 10,846,208 B |

两臂前后读回库结构。基线便签库在首轮产生 8 张无关表和 65 次进程逻辑写入，候选臂只存在初始 `notes`，计时期间零写，原数据库时间戳保留。基线由第 5.013 秒起每约五秒出现一次读数跳变。候选各轮五秒间隔相同。两版短窗进程 CPU 增量在 GetProcessTimes 的计费粒度内均为 0。工作集差跨独立来宾并含宿主的其他静置行为，列为复验观测。

[正式基线原始样本](installed-baseline-a54ed82.jsonl)、[实际安装候选原始样本](installed-candidate-e5bfb07.jsonl)保留两臂每样本的 CPU、工作集和 I/O 计数。

同 `a54ed82` 用相同的原生 AOT 诊断埋点和正常零格子便携入口各测四个真实计时器周期。进入后台线程后，在原生提交开始及结束记录 `GC.GetAllocatedBytesForCurrentThread` 的差，日志输出置于读数之后。基线首次 12,608 B，后续每轮 12,448 B。候选建立缓存首次 16,880 B，后续每轮 144 B。三次稳态墙钟基线 980–1,823 μs，候选 89–123 μs。实际 CPU 判断仍使用上述无埋点安装结果。[分配基线](allocation-baseline.jsonl)及[分配候选](allocation-candidate.jsonl)

## 行为

日历／待办扫描使用短生命周期只读 SQLite 快照。缺业务表为无结果，缺回执表按此前空回执处理。投递成功后，仍只写入对应业务的去重回执。空源缓存用实际文件卷及文件标识、写入和状态变更时间及 SQLite 回滚日志模式的事务计数识别。一次只读源检查在版本一致时缓存结果，文件元数据无法确认、存在回滚日志或处于 WAL 时执行原检查。含日程或未完成且具有到期项的待办继续按原调度扫描。空日历的已检查时间仍每五秒推进。

## 到期、回执与兼容性

在候选 MSI 的无格子普通入口保持原来的 5 秒定时器。纯便签状态先跨过一次定时点并再次确认只有 `notes`。候选正式定时试验使用现有静音原生模态，不依赖系统 MessageBox 的前台焦点；初次系统弹窗试验已显示真实日程与待办，自动确认脚本在该路径不稳定。候选的既有托盘重挂载测试覆盖普通系统弹窗确认和回执。

| 正常到期场景 | 真实提示晚于截止点 |
| --- | ---: |
| CLI 在已有空源缓存的进程运行期间新增未来日程 | 2,556.49 ms |
| CLI 新增待办后，以外部 SQLite 事务设未来截止点 | 3,554.28 ms |
| 同样大小 81,920 B、保留原 mtime 的原子换库 | 2,547.76 ms |
| 主文件处于 WAL 时经 CLI 写入未来日程 | 2,581.61 ms |

实际确认弹窗后逐项读回对应回执。日程与待办额外各跨一个正常定时点复验去重。候选无格子的正常便携入口另通过 `widget-sync-live.py --mounted` 的真实同步入站、SQLite WAL 读者及并发写入，以及 `remount-reminders.py` 的独占争用、老托盘释放、新托盘投递及回执唯一性。旧争用夹具已改为在真正投递写回前容许回执表尚未创建。[候选 MSI 正常计时原始结果](installed-timer-wake.json)

最终代码重放到 `2e5ae3c` 后，`dotnet publish src/DeskKit.App -c Release -r win-x64` 成功。诊断可在工作树根应用 [后台线程分配准备脚本](reminder-allocation-diagnostic.py)，分别对原源和候选重新发布，再用 `installed-reminder-polling.py --trace-app <App.exe> --cli <CLI.exe> --seconds 22 --output <新文件.jsonl>`。计数日志留在诊断构建。

## 复跑

在隔离来宾使用 `run-installed-reminder-polling-sandbox.ps1`，夹具根包含实际 MSI 和嵌入式 Python，`tests` 下放入 `installed-reminder-polling.py`、`working_set_pages.py`、`mounted-host-performance.py`、`fence-refresh.py`、`calendar_window.py`。添加 `-VerifyTimers` 时再放入 `reminder-source-wake.py`，按正常计时验证未来到期、CLI、原子换库及 WAL。只有正向回归的运行可用 `-TimersOnly`。采页与 I/O 原理参见 [GetProcessIoCounters](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-getprocessiocounters)、[GetProcessTimes](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-getprocesstimes) 和 [SQLite 文件格式](https://www.sqlite.org/fileformat.html)。
