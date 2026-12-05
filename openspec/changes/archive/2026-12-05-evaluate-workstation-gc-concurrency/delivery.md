# 交付

提交信息 test(perf): evaluate workstation GC concurrency

## 结论

保留默认工作站后台 GC。同一正式安装包的两组四窗工作集一降一升。两种大库场景在关闭并发后自然静置都更高，且候选有一轮 657.29 ms 冷启动越过 500 ms 上限。所有恢复操作和格子文件像素刷新完成。

## 有效模式与后台线程

SDK 11.0.100、Microsoft.DotNet.ILCompiler 11.0.0、22631.3296，App 项目同时沿用 1,572,864 B Gen0 预算和发布的 win-x64 原生布局。ILC 没有显式并发覆盖。仅对隔离运行的 App 子进程设置 DOTNET_gcConcurrent=0，实际输出由 Interactive／ConcurrentGC=True 变为 Batch／False；强制设为 1 恢复默认。三者 IsServerGC=False、HeapCount=1，其他记录的 GC 参数一致。配置读取由有效运行时接口返回。 [.NET 并发 GC 配置](https://github.com/dotnet/docs/blob/main/docs/core/runtime-config/garbage-collector.md)

诊断同一 Native AOT App 的 SHA-256 为 5c95048ff0f355621e264851f6bf629c7ea17a5773d65c204fed540dd0285798。640 次 384 KiB 的自然 LOH 分配持续触碰实际页，仅保留 24 个活动缓冲。默认和强制开启臂出现 .NET BGC 线程，末次后台 GC 索引 25／27。关闭并发臂未出现该线程，后台索引为 0，末次阻塞完全 GC 索引为 26。收集索引是序号，Gen2 收集计数另在原始行中。未主动触发 GC。工作站线程按需创建，运行时源码也定义了空闲等待后可能退出的路径。 [线程创建和等待](https://github.com/dotnet/runtime/blob/main/src/coreclr/gc/background.cpp) [有效编译参数](ilc-effective-options.txt) [默认](mode-default.txt) [关闭](mode-0.txt) [开启](mode-1.txt)

## 正式安装四窗与高负载

Windows Sandbox 22621.3296，使用一次真实每用户安装，交错启动同一签核 App。包源自 eb4f3c6 的相同产品代码，产物在便签异步交付中由 67a3190 构建。无参数入口、相同 MSI 1.0.13、相同 App／CLI／守护与 SQLite。只有进程树的并发环境不同。已安装 App SHA-256 c17c095c3cc05e832d9fd2b4a572e418ee0f1a68565c25ef6d2a77988858b8ef，MSI SHA-256 b15e41106d40a053aa43a13223c6b60848d1885b034c4782ce30907ae995a27e。第一对纯文字默认先且正常退出，第二对保存 PNG 阻塞先且强杀；保持隔离原始桌面文件和图片。

| 对／模式 | 冷启动可用 ms | 首次静置 B | 四窗合计 B | 四窗宿主私有页 B | 大库后静置 B | 最慢真实刷新 ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 文本／默认 | 361.60 | 20,635,648 | 26,333,184 | 4,620,288 | 33,533,952 | 135.1207 |
| 文本／关闭 | **657.29** | 20,312,064 | 25,796,608 | 4,296,704 | 34,435,072 | 161.2054 |
| 图片／关闭 | 271.61 | 20,721,664 | 26,271,744 | 4,694,016 | 35,987,456 | 166.4002 |
| 图片／默认 | 248.62 | 20,541,440 | 26,165,248 | 4,571,136 | 33,841,152 | 135.8593 |

两对四窗分别 −536,576 和 +106,496 B。文字比较中的守护自身减少 229,376 B，守护是独立的原生程序。宿主私有页分别 −323,584 和 +122,880 B。重负载后自然静置分别 +901,120 和 +2,146,304 B，保留完整宿主与守护工作集。正常四窗与重负载的阶段快照都只取得 .NET Finalizer 等命名线程，未观测到 .NET BGC；这些是离散观测。工作集差异无法归因到后台线程。真实文件和目录冷暖新增、移除及 Shell 图标像素均核对，正常／强杀恢复守护全部返回 0。 [正式安装原始四轮](installed-pairs.jsonl) [来宾状态](installed-status.txt)

每臂先完成普通四窗和格子验收，然后在隔离库追加 6,000 个便签、6,000 个待办和 6,000 个日程。四次月份当前日期刷新都真实检查 12,001 行，便签的原生字符消息与月历请求共用窗口队列。四次搜索在真实 ListBox 找到各自大库末端目标，同时向便签写入字符，最后搜索关闭且内容落盘。下表使用每臂四个实测样本的最大值。包含原生消息、实窗读回和轮询成本。

| 对／模式 | 刷新月历同时编辑 ms | 搜索同时编辑 ms | 到实际搜索结果 ms |
| --- | ---: | ---: | ---: |
| 文本／默认 | 450.22 | 8.66 | 227.84 |
| 文本／关闭 | 440.89 | 6.75 | 168.75 |
| 图片／关闭 | 437.29 | 7.72 | 166.88 |
| 图片／默认 | 402.11 | 6.22 | 163.97 |

实际搜索和月历的尾值方向随场景变化。保持 GC 默认模式。


## 冷启动异常分段复验

657.29 ms 的原始正式安装值来自进程启动后顺序观察映射格可见、托盘 HWND、恢复便签可见、Explorer 图标接管，再等托盘回应。原始探针只记录最终可用时间，无法将这一次的超线归到某一步。反序正式安装的关闭并发臂可用 271.61 ms，仍保留首次失败。

另用相同 App SHA-256 在 22631 安全挂载入口做三对正反序，读取首次格子提交 QPC、初始化完成 QPC 及恢复便签和托盘响应，使用真实窗口和守护，保持原主机的 Explorer 图标偏好。默认可用 240.64／227.17／224.45 ms，关闭并发为 229.74／230.83／228.60 ms；六轮均未重现 657.29 ms。安全入口跳过真实图标接管，正式来宾的单次异常仍无法从该复验定位；超线仍计入正式安装结论。 [安全挂载启动原始分段](safe-startup.jsonl)

## 复跑

在干净 eb4f3c6 工作树应用 diagnostic.patch，用 dotnet publish src/DeskKit.App -c Release -r win-x64 -o <隔离路径> 构建原生 App。通过可等待进程的脚本启动 DeskKit.exe --diagnose-gc-concurrency，分别在清除并发环境变量、DOTNET_gcConcurrent=0 和 =1 的进程中收集标准输出。宿主安全启动使用 tests/smoke 作为 PYTHONPATH，python -B -X utf8 gc-startup-phases.py --app <同源产品 App> --cli <CLI> --out <JSONL> --pairs 3。 [机制诊断补丁](diagnostic.patch) [启动脚本](gc-startup-phases.py)

正式安装将上述同一 MSI 和 App SHA-256 分别以 DeskKit-x64.msi、app-sha.txt 放入禁用网络及剪贴板的 Sandbox 只读 C:\fixture。把 tests/smoke 加入 fixture 的 tests 子目录，在测试副本应用 installed-after-refresh.patch，加入 installed-gc-pairs.py、Python 和 run.ps1，映射可写 C:\results。安装脚本从真实装好路径无参数启动 App，且仅对子进程设置并发模式。 [只读观测入口差异](installed-after-refresh.patch) [安装测试](installed-gc-pairs.py) [来宾入口](run.ps1)
