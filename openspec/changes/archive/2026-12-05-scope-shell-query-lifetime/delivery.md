# Shell 短调用的实装对照

建议提交消息为 perf(shell): release system library references after short desktop queries

## 方案及范围

系统已知目录、SSF_HIDEICONS 和桌面菜单变更通知按次加载系统目录下的 Shell32，并在完成调用后释放各自引用。SHGetKnownFolderPath 的输出由 CoTaskMemFree 释放。保留 None 和 DoNotVerify 标志、漫游及本地数据根的环境变量回退、非 Windows 原逻辑、桌面恢复前后的读回、OLE 及文件菜单接口。

## Windows Sandbox 22621 实装

正式 1.0.13 与候选均为 win-x64 Native AOT。候选 ZIP SHA-256 为 c354bf4824fcd19f94767e43d0a436a870b18dd19936e84c2b3590609aab097e。ABBA 四次独立安装均核对 MSI、宿主、CLI、SQLite、守护的 SHA-256。隔离的用户桌面重定向到 RedirectedDesktop，实际无参挂载，内置搜索，普通四窗后原生文件菜单展开、关闭再静置。第二对预置同所有者的缺项菜单并核验补全八项。完整数据见 [原始行](evidence/measurements.jsonl) 和 [载荷散列](evidence/payloads.json)。

| 顺序 | 可用 ms | 首静置 B | 四窗 B | 菜单后 B | 恢复 ms |
|---|---:|---:|---:|---:|---:|
| 正式 | 390.82 | 21229568 | 26783744 | 35065856 | 正常 55.11 |
| 候选 | 276.16 | 19247104 | 25038848 | 34770944 | 正常 72.95 |
| 候选 | 292.63 | 19353600 | 25247744 | 35119104 | 强杀 51.18 |
| 正式 | 311.86 | 21151744 | 26406912 | 44347392 | 强杀 64.96 |

四窗仅宿主两对分别减少 1,515,520 和 1,159,168 B。第一对守护另减少 229,376 B，第二对守护相同。两个系统 DLL 的宿主驻留分别由 1,011,712 与 1,060,864 B 降到 0。四轮各四次文件与目录变更的真实像素均通过 200 ms，正常退出和强杀的图标偏好及可见性恢复通过。候选两轮四窗仍超过 25,000,000 B，原生菜单后两个 DLL 合计又占 3,465,216 B。采纳短调用优化，4.19 保持开放。

首次来宾的菜单夹具将注册表子路径中的反斜杠数字解释成控制字符。保留[原失败](evidence/initial-registry-error.txt)和[先前有效一对](evidence/initial-pair.jsonl)，修为原始字符串后整组重跑，表中仅计重跑。

## 复跑

在隔离副本对 tests/smoke 使用 git apply --unidiff-zero 应用 [采样补丁](evidence/installed-desktop-performance.py.patch)，将 [对照入口](evidence/paired-installed-desktop.py) 和 [菜单探针](evidence/installed-shell-menu.py) 放到该目录。在禁用网络和剪贴板重定向的 Windows Sandbox 运行 Python 3.13，参数为 paired-installed-desktop.py --baseline baseline.msi --candidate candidate.msi --metadata payloads.json --output measurements.jsonl --pairs 2。结果放入空白可写目录，输入只读。运行 python report.py measurements.jsonl 复核分阶段工作集。

## 发布与恢复回归

使用 .NET SDK 11.0.100。dotnet test DeskKit.slnx -c Release 首次使用 --no-restore 缺测试资产，还原后 56 + 1 全通过。整合 d50c908 后重跑 57 项均通过，dotnet publish src/DeskKit.App -c Release -r win-x64 成功。上表是月历合入前构建的候选，与整合后的组合测量分开。[AOT 输出](evidence/aot.txt) [测试输出](evidence/tests.txt)

tests/smoke/icon-watchdog.ps1 -Published 指向解开的候选 ZIP。正常释放和模拟崩溃均退出 0，损坏快照退出 1 且保留，错误所有者没有收到握手。[守护输出](evidence/watchdog.txt)

## Explorer 快速松键复核

首次随 MSI 流程运行的候选 ZIP 和另一次独立候选来宾都在 Ctrl 拖入后缺少源文件，脚本已经找到目标并核对了内容。对应的首轮正式包通过。两组在抬起鼠标后继续按住修饰键 500 ms，均通过复制、Shift 移动、冲突取消和拖动取消。见[首次失败](evidence/initial-drop.txt)、[独立失败](evidence/candidate-fast.txt)、[正式包](evidence/base-fast.txt)、[延迟补丁](evidence/explorer-fence-drop-sandbox.ps1.patch)、[候选](evidence/candidate-held.txt) 和 [正式](evidence/base-held.txt)。

每个版本另开一个干净来宾，使用 [交替探针](evidence/repeat.patch) 按 0 与 500 ms 交替六轮。每次目标存在后等 700 ms 再检查源文件是否存在。正式和候选均保留全部六次源文件，目标散列一致。[正式记录](evidence/base-repeat.txt) [候选记录](evidence/candidate-repeat.txt)

合入月历的诊断版在同样的交替脚本中记录原生调用，六次 Drop 输入均为 8（MK_CONTROL），原生返回 1（DROPEFFECT_COPY），无错误。插桩会改变消息时序，未捕获原失败时的键状态。[诊断补丁](evidence/trace.patch) [逐事件记录](evidence/keys.txt) [文件状态](evidence/trace-keys.txt)

最后按候选、正式顺序分别新建来宾。两组均使用 SHA-256 为 10D7A279C0F1EA35867DFFDCDD2CB799BC1DC9C043EDFFE27BA3439B9D411203 的原始 tests/smoke/explorer-fence-drop-sandbox.ps1，直接运行同一批未插桩 ZIP。首次 Ctrl 快放两端散列一致，Shift、冲突取消、拖动取消和退出均通过。[候选复验](evidence/candidate-fast-recheck.txt) [正式复验](evidence/base-fast-recheck.txt)。原始两次源路径缺失仍需跟踪，未能稳定复现或确定原因。保留生产拖放实现和快放验收。

四轮对照像素记录的最大上界为 136.6757 ms。验证覆盖 22621 单屏。
