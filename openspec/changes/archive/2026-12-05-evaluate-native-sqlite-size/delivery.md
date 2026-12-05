# 交付记录

## 生命周期与预算

正式 MSI 文本四窗宿主 SQLite 映像 1,273,856 B，共 311 页。旧实测首静置 SQLite 为 1,048,576–1,134,592 B，待办和月历后为 1,064,960–1,146,880 B。打开并实际查询搜索又增加 163,840–208,896 B，随后关搜索、开关设置和四窗静置都保持 1,273,856–1,310,720 B。另一个已归档的 22631 原生堆样本在关搜索后观察到 SQLite 活动分配归零。映像页仍在，因此把搜索单独移出无法针对大部分驻留，旧的搜索数据进程真机对照没有稳定净收益。即使把旧文本样本整段 SQLite 从总量假想扣除，两个结果仍为 25,223,168 和 25,120,768 B。 [已安装分页](../2026-12-05-attribute-current-installed-m5/four.jsonl) [旧原生堆](../2026-12-04-attribute-widget-private-pages/diagnostic-1.jsonl) [搜索数据进程](../2026-12-04-evaluate-search-data-worker/delivery.md)

- 正常无参宿主先调用 Program 的 MountedDesktop 初始化，再经 NoteSession.Restore 检查数据库是否存在。存在则调用 NoteStore.List，首次打开 SQLite 并执行便签表 schema。无数据库且无待同步或其他触发者时，此步直接返回。
- 便签编辑以最后一次 EN_CHANGE 后 300 ms 防抖写入，关闭时提交未写草稿。移动、属性修改及图片关联也写入。待办和日历在打开和选择变化时查询，编辑及重复实例路径含事务。WidgetDatabase.Open 的连接关闭后不留池。
- Alt+X 打开时读取组件快照并生成 FTS5 trigram，输入事件刷新组件和文件索引。QuickSearchWindow.Dispose 清理两个索引及其连接。原生静态 P/Invoke 保持 DLL 装入。
- 关窗后托盘仍每 5 秒检查提醒。能证明源未变且提醒下界在未来时，检查可跳过 SQLite。否则仍读事务快照，真实送达后写回执。同步启用时由目录通知触发，从 SQLite 备份或应用待导入快照，导入经即时写事务后刷新组件。旧库、锁状态、WAL、新的 CLI 写入与恢复仍走现有逻辑。

## 同源原生隔离验证

使用 SQLite 3.53.4 官方 amalgamation，下载 ZIP SHA-256 为 1e71ddf93849c6a6ecf58b827c0692073d2dd7ee40196158068f7b29f422e87d。三份 DLL 的 sourceid 完全匹配 bf7c7f30031888f4e796e429ab3978879485813aaca6f641c7b33e4e09459bcc。原 DLL 编译器标记 1951，自编 /O2 和 /O1 均 1952，全部其他可见编译选项一致。371 项导出名及序号逐项相同，只依赖 KERNEL32.dll。四个 SQLite 核心源码之外的 Key/Rekey 导出在原版指向同一返回 SQLITE_ERROR 的代码，隔离构建刻意保持同一结果。资源版逐字节保留原版本信息和 asInvoker manifest。首版未启用 CFG，仅留实测原型证据。所有挂载与安装比较使用编译和链接都启用 CFG 的 DLL。原和两臂 DllCharacteristics 均为 0x4160，GuardFlags 为 0x10017500，CFG 实有函数表，计数原版与 /O2 0x43A、/O1 0x43F。 [SQLite 3.53.4 官方发布](https://sqlite.org/releaselog/3_53_4.html) [映像复核](evidence/pe-load-config.txt)

旧 DLL 与 /O1 双向 WAL 库能重新打开并查出 FTS5 Unicode trigram、FTS4 与 RTree，事务回滚和提交、在线备份、完整性检查和旧加密接口返回码通过。资源对齐版打开相同模式的已存 WAL 数据库后，原版、/O2、/O1 的实际驻留为 1,384,448、1,388,544、1,056,768 B，.text 为 297、299、218 页。 [早期原型](evidence/interop.jsonl) [CFG 原型](evidence/guarded-interop.jsonl) [资源一致版本](evidence/resourced-interop.jsonl)

## 真实安全挂载

在 Windows 22631 主机用 ded1a31 正式 ZIP 的同一 App、CLI 和守护，保留用户真实桌面图标偏好，隔离临时目录，正常挂载装配和开搜索/设置后观测四窗。通过 QueryWorkingSet 取实际 DLL RVA，分别校验加载路径和 PE 区段。试验按 NuGet、/O2、/O1 各一轮。后两份为有 CFG 的首版，两者都尚未嵌入资源；正式 MSI 继续比较资源一致版。

| SQLite DLL | SQLite 首静置 B | SQLite 四窗 B | .text 页 | 宿主及守护合计 B | 可用 ms | 最大刷新像素上界 ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| NuGet | 999,424 | 1,277,952 | 270 | 36,880,384 | 217.87 | 192.60 |
| 1952 /O2 | 999,424 | 1,265,664 | 268 | 36,139,008 | 203.09 | 195.79 |
| 1952 /O1 | 843,776 | 966,656 | 196 | 37,715,968 | 208.97 | 193.46 |

/O1 相对原版本和同工具链 /O2 分别少 311,296 和 299,008 B 的映像驻留。宿主加守护合计在该顺序上升。正常退出两次、强杀一次后均完成守护恢复。 [安全挂载原始 RVA 与合计](evidence/mounted-guarded.jsonl)

## 安装态

Windows Sandbox 22621 的正式 1.0.13 MSI 与同一 ZIP 派生的隔离 MSI，按原→/O1、/O1→原两对交替安装和卸载。两臂 App、CLI 和守护的摘要逐字节一致，隔离 ZIP 唯一改变项是资源一致的 CFG DLL。验证已安装 DLL 的摘要后以无参真实桌面挂载，完成搜索、设置和无遮挡四窗，核对文件与文件夹原生像素，第一对正常退出、第二对强杀。 [安装载荷摘要](evidence/payloads.json) [四轮原始数据](evidence/installed.jsonl) [进程退出记录](evidence/installed-status.txt)

| 对照 | SQLite B | 宿主 B | 守护 B | 四窗合计 B | 可用 ms | 最迟刷新像素 ms | 恢复 ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 原版 | 1,277,952 | 23,953,408 | 2,428,928 | 26,382,336 | 381.07 | 135.24 | 80.95 |
| 1 /O1 | 970,752 | 23,441,408 | 2,203,648 | 25,645,056 | 271.86 | 165.27 | 85.04 |
| 2 /O1 | 970,752 | 23,883,776 | 2,203,648 | 26,087,424 | 265.69 | 135.30 | 70.71 |
| 2 原版 | 1,277,952 | 24,088,576 | 2,203,648 | 26,292,224 | 264.47 | 135.34 | 62.68 |

两对安装态 SQLite 均减少 307,200 B。宿主分别减少 512,000 和 204,800 B，合计分别减少 737,280 和 204,800 B。第一对守护工作集的 225,280 B 差额独立于 SQLite 驻留，第二对守护相同。四轮可用均小于 500 ms，实际文件及文件夹像素均在 200 ms 内，正常和强杀恢复均通过。候选两轮合计均超过 25,000,000 B。

## 判定

保留 NuGet 官方依赖。约 0.31 MB 的驻留缩减在 SQL 路径、宿主和正式安装中均可重现。总量在安全挂载顺序上升，正式安装的两次均仍超预算，现有证据不足以承担独立原生供应链和持续 SQLite 更新回归成本。父案 25 MB 项保持待验。实验包及暂存二进制保留在隔离目录。

## 复现

使用 x64 Native Tools 环境，将官方 SQLite ZIP 解到隔离测量目录，并将 ded1a31 正式便携包解到其 nuget 子目录。执行本案 build-variant.ps1 两次分别指定 -Optimization O2、O1，加 -WithoutPackageResources 可复现主机初轮。用 mounted-rva.py 指定 --root 为隔离目录、--smoke 为仓库 tests/smoke、--out 为新文件，最后给出 nuget o2 o1。用 check-interop.py 指定 DLL、数据库、seed 或 reopen 和 tests/smoke 路径，先用原版 seed 再用另一 DLL reopen。安装态用最新正式 1.0.13 ZIP、make-candidate-zip.py 和 resourced-o1 实验 DLL 生成只差同名 DLL 的临时 ZIP，用原 scripts/package-installer.py --portable 构建诊断 MSI。来宾挂入两个 MSI、payloads.json、本案 paired-installed-sqlite.py、配套 tests/smoke 和 x64 Python，由 run-installed-sqlite.ps1 启动。
