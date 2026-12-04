## 1. 验收

- [x] 1.1 测定宿主与守护的可重复工作集及常驻模块。
- [x] 1.2 对照 COM、原生窗口合成及入口线程，记录可释放资源与回归结果。
- [ ] 1.3 保留 OLE 与可见格子的交互，使同口径合计低于 20,000,000 字节。

## 2. 可见组合复验

App 与守护源于 `2675e08`，Windows 11 x64 22631、单屏 96 DPI、.NET SDK 11.0.100。`dotnet publish src/DeskKit.App -c Release -r win-x64` 退出 0。使用原 [可见组合脚本](../archive/2026-12-04-reduce-m2-resident-memory/measure-preview-and-guard.ps1)，保持一个含 12 个临时文件的映射格、托盘、监听和独立守护握手。静置 5 秒后累加原始 `WorkingSet64`。

| 轮次 | 宿主 | 守护 | 合计 |
| --- | ---: | ---: | ---: |
| 1 | 18,558,976 B | 3,584,000 B | 22,142,976 B |
| 2 | 18,399,232 B | 3,579,904 B | 21,979,136 B |
| 3 | 18,481,152 B | 3,584,000 B | 22,065,152 B |

正式 AOT 的 `fence-mapping.ps1` 重跑验证映射 HWND 注册、隐藏撤销、显示重新注册、导航、返回、解除映射、原文件和正常退出。`fence-render.ps1 -RequireHardware` 的四种样式保留硬件目标、真实图标和文字像素。当前三轮超出 20,000,000 B 约 1.98–2.14 MB。完整接管 Explorer 与真实桌面文件的状态未改动。

后续主线 `a67c944` 再发布并沿用同口径，三轮宿主/守护/合计为 18,595,840/3,584,000/22,179,840 B，18,444,288/3,584,000/22,028,288 B，18,616,320/3,584,000/22,200,320 B。映射窗口的 OLE 注册、隐藏解绑、恢复显示及目录导航全部通过。

## 3. 资源归因

- 入站前可见→隐藏两轮为 19,877,888→17,113,088 B、19,943,424→17,178,624 B。入站后可见→隐藏且已验证撤销 OLE 两轮为 22,196,224→19,517,440 B、22,142,976→19,460,096 B。两边隐藏均回收约 2.7 MB，差额在注册生命周期结束后未消失。
- 可见持有 OLE 的映像抽查中，约 1.30 MB 的 `combase.dll`、0.36 MB 的 `twinapi.appcore.dll`、0.21 MB 的 `clbcatq.dll` 和 0.13 MB 的 `dataexchange.dll` 保持驻留。非发布对照仅省略系统 `RegisterDragDrop` 后为 20,316,160 B，同阶段功能产物为 21,979,136 B，差 1,662,976 B，参照 [入站子案](../archive/2026-12-04-drop-files-into-mapped-fences/tasks.md)。
- 守护保持 3.58 MB 左右，主要由 Windows 映像占用。一次进程页归因含 `ntdll.dll` 2,187,264 B、`KERNELBASE.dll` 442,368 B、`apphelp.dll` 278,528 B，本程序映像约 16–24 KB。
- 原生窗口两个私有区域分别约 1,499,136 和 1,265,664 B。现有逐像素层使用 `UpdateLayeredWindow`；临时对照加入 `WS_EX_NOREDIRECTIONBITMAP` 后合计 22,024,192 B，这两个区域的常驻量一致，窗口刷新仍可见。[Windows 分层窗口](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features#layered-windows)
- 保持已注册 OLE，诊断版使用 `CoFreeUnusedLibrariesEx` 以 1,000 ms 延迟标记候选，在 1,250 ms 后再次调用。合计 22,069,248 B，上述 OLE 模块仍驻留。[COM 库候选释放规则](https://learn.microsoft.com/en-us/windows/win32/api/combaseapi/nf-combaseapi-cofreeunusedlibrariesex)
- 诊断版把消息循环移回直接以 STA 初始化的入口线程，合计 22,175,744 B；目录选择和 OLE 注册仍通过，未降低占用。上述对照已还原，正式产物无改动。

分开测量的无格子轻办公驻留仍可用于 M5 定位。该样本与守护、映射格组合使用不同入口，保留各自的原始读数。[轻办公生命周期实测](../archive/2026-12-04-measure-widget-residency/tasks.md)

[M5 挂载组合的重复测量](../archive/2026-12-04-measure-m5-mounted-host/tasks.md)已用一种入口覆盖真实挂载、可见文件格、持续守护和五种按需窗口。基线 `50482d9` 搜索打开时为 44.38～46.02 MB，五窗关闭后约 36.8 MB，非空四窗可见且搜设已关闭时为 48.59～49.43 MB。25 MB 仍开放。

## 工具链体积优化对照

在 7ae383e 同一产品基线上复测。正式 AOT 包 SHA256 为 bd10094a9ec4a3e5905c77278bb9beb201e2e1e7ed3f1e161f01250b886d8c7c。沿用已归档的 measure-preview-and-guard.ps1，映射格持续可见，三次宿主与守护合计 22,315,008 / 22,327,296 / 22,134,784 B。

只把 App 发布参数改为 OptimizationPreference=Size，EXE 为 5,922,816 B。原口径三次合计 23,318,528 / 23,408,640 / 23,371,776 B，静置占用更高。产品项目保持既有配置。两组均超过阶段门槛，1.3 继续开放。

## 4. Windows 可见分层页归因

使用相同的 12 文件映射格及现有守护握手。原样本为 320×450，保持 OLE 和原始 `WorkingSet64` 口径。独立诊断在静置读数之后，用 Windows `QueryWorkingSet` 对目标进程页分组，以 `VirtualQueryEx` 区分私有、映射及映像，托盘只隐藏隔离的测试格子后再采样。页分布辅助归因，验收继续读取未经调整的进程工作集。另试两个尺寸仅定位分配行为。

| 测试格尺寸 | 可见私有页 | 隐藏私有页 | 退去 |
| --- | ---: | ---: | ---: |
| 160×225 | 3,518,464 B | 1,556,480 B | 1,961,984 B |
| 320×450 | 4,419,584 B | 1,654,784 B | 2,764,800 B |
| 640×900 | 7,831,552 B | 1,609,728 B | 6,221,824 B |

三种尺寸均出现约 1,499,136 B 固定私有区。另一块随窗口像素数近似成比例，320×450 时为 1,265,664 B。固定匿名映射 577,536 B 在 320×450 的隐藏前后均存在。静置页中未观察到 D2D、DirectWrite、DXGI 或 D3D11 映像常驻。归因方法参见 [Windows 工作集信息](https://learn.microsoft.com/en-us/windows/win32/psapi/working-set-information)。

在 `0c5def9` 对照原产品与预先固定 HWND 几何、以 `psize=NULL` 上传的诊断发布版。固定口径基线 21,975,040 / 21,934,080 / 21,975,040 B，试验 21,417,984 / 21,315,584 / 21,327,872 B，少一份约 0.58 MB 匿名映射；但亚克力动态切换时真实 `PrintWindow` 持续为黑，因此舍弃。预设几何后保留明确 `psize`（21,946,368 B），以及改用 `UpdateLayeredWindowIndirect(ULW_ALPHA | ULW_EX_NORESIZE)`（21,958,656 B）均通过亚克力原生像素，与基线同量级。产品维持已经验证的逐像素上传。尺寸参数语义见 [UpdateLayeredWindow](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-updatelayeredwindow)。

## 恢复守护的兼容性清单对照

在 Windows 11 22631、`e984520` App AOT 发布物的两份副本上运行同一 `measure-preview-and-guard.ps1`。格子尺寸为 320×450，可见的映射目录有 12 个文件；守护握手成功后等待 5 秒，分别读取两个进程的工作集。原始 Guard PE 没有清单资源，诊断副本使用 SDK 的 `mt.exe` 嵌入 amd64、asInvoker 和 Windows 10/11 supportedOS 清单，其他文件一致。

| 顺序 | 守护版本 | 宿主 B | 守护 B | 合计 B |
| --- | --- | ---: | ---: | ---: |
| 1 | 原版 | 18,608,128 | 3,596,288 | 22,204,416 |
| 2 | 诊断版 | 18,460,672 | 3,588,096 | 22,048,768 |
| 3 | 诊断版 | 18,444,288 | 3,579,904 | 22,024,192 |
| 4 | 原版 | 18,464,768 | 3,575,808 | 22,040,576 |

按相邻两对比较，诊断守护先少 8,192 B，再多 4,096 B。未观察到可重复的守护减量，正式发布沿用原生守护构建。四次组合均超出 M2 的 20 MB 指标。
