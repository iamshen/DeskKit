# 交付

提交信息 `test(perf): evaluate native input residency after auxiliary STA exit`

## 结论

同进程退出短寿命原生 STA 未释放输入栈。三个辅助臂关闭 EDIT 后，六个输入相关模块各为 2,678,784 B。平衡 `OleUninitialize`、退出消息循环并确认 Windows 线程句柄已触发后，各为 2,682,880 B。再等五秒没有变化。相对仅关窗，全进程工作集每轮多 8,192 B，其中私有驻留少 28,672 B、映像多 36,864 B。原宿主主线程 STA 和 OLE 注册一直有效。保留当前产品，不搬迁 DeskKit 编辑器。

此前的原生焦点对照确认主窗口关闭后模块持续驻留，独立搜索进程对照发现关窗内存有收益但首次可用大幅回退。顶层便签与 WIC STA 清退实验处理的是不同问题。未找到原生 EDIT 已真实输入且仍留在同一进程、只结束辅助 STA 的旧对照。 [实际安装焦点归因](../2026-12-04-isolate-input-focus-residency/delivery.md) [独立搜索进程](../2026-12-04-evaluate-search-session-process/delivery.md) [独立顶层便签](../2026-12-04-verify-normal-note-ime-window/delivery.md)

## 实测口径

Windows Sandbox 22621.3296。MSVC x64 在 VS Native Tools 使用 `/O1 /MT` 构建同一个原生 EXE，两臂各启动新的进程，顺序为主→辅助、辅助→主、主→辅助。进程主窗口用 `OleInitialize` 建立实际 STA、注册原生 OLE `IDropTarget`，并在终点验证仍可以响应、且第二次注册返回 `DRAGDROP_E_ALREADYREGISTERED`。对照直接在主 STA 创建同一个标准 EDIT；候选由新增 Windows 线程在自己的 STA 创建。两臂保持相同 EDIT 样式，辅助线程退出前不做显式 DLL 或工作集清退。

每次先显示且确认 EDIT 未获焦。只在来宾内核对 `WindowFromPoint` 后通过 `SendInput` 真点击，读取真实前台 HWND 与 `GetGUIThreadInfo` 焦点，再通过虚拟键 Z 的按下与释放让原生控件收到字符 `z`。先关闭编辑窗与 EDIT 子窗，候选确认线程句柄仍未触发。再发 `WM_QUIT`、按本线程顺序调用 `OleUninitialize` 并读回实际线程退出。主臂保留 OLE 并在相同时间取样。测试六轮均保留来宾原来的键盘布局标识 0x08040804，实际控件读回拉丁字符 z。未切换输入法或验证拼音候选与上屏。

每次先从目标进程外读未调整的完整工作集，再以 `QueryWorkingSet` / `VirtualQueryEx` 读其映像、私有、映射页。输入组沿用旧案的 `coreuicomponents.dll`、`textinputframework.dll`、`coremessaging.dll`、`msctf.dll`、`oleacc.dll`、`oleaut32.dll`。无其他测试子进程、守护或 DeskKit 产品参与读数。COM 文档规定初始化和反初始化必须成对；该调用关闭相应 apartment，本对照另用实际测量判断是否释放其他输入资源。 [OleUninitialize](https://learn.microsoft.com/en-us/windows/win32/api/ole2/nf-ole2-oleuninitialize) [GetGUIThreadInfo](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getguithreadinfo)

## 数据

以下全部以字节计。六轮 OLE 准备阶段的输入模块均为 167,936，显示而未获焦时不变。实际焦点激活同一组系统模块，录得约 2.46–2.48 MB；实际 Z 键后为 2.54–2.56 MB，与产品焦点归因同量级。所有六次实际键入和窗口正常退出均通过。

| 对 | EDIT 所在线程 | 工作集起点 B | 只关窗输入映像 B | 五秒静置输入映像 B | 五秒完整工作集 B |
| --- | --- | ---: | ---: | ---: | ---: |
| 1 | 主 STA | 8,372,224 | 2,568,192 | 2,568,192 | 11,939,840 |
| 1 | 辅助 STA | 7,901,184 | 2,678,784 | 2,682,880 | 11,669,504 |
| 2 | 辅助 STA | 7,917,568 | 2,678,784 | 2,682,880 | 11,685,888 |
| 2 | 主 STA | 7,933,952 | 2,547,712 | 2,547,712 | 11,497,472 |
| 3 | 主 STA | 7,913,472 | 2,547,712 | 2,547,712 | 11,485,184 |
| 3 | 辅助 STA | 7,933,952 | 2,678,784 | 2,682,880 | 11,726,848 |

每对先以各自 OLE 准备阶段作为基线，辅助路线到最终多 200,704／204,800／221,184 B。首对绝对工作集较低来自起点的差异。三个辅助进程末端各有 CoreUIComponents 708,608 B、TextInputFramework 585,728 B、CoreMessaging 544,768 B、MSCTF 540,672 B、OleAcc 151,552 B、OleAut32 151,552 B。结论只覆盖该来宾、标准 EDIT 和未改变的默认输入布局。没有操作宿主物理输入、真实剪贴板或产品数据。 [六轮原始工作集和页面](pairs.jsonl) [来宾状态](status.txt) [环境](version.json)

## 复跑

使用 VS x64 Native Tools 执行本案 `build.cmd`。本次 `probe.exe` SHA-256 为 `FC8C8A7A07FA181F69F015B8795486AE0171DEA890D7905E68C3B769CBA1466E`。在禁网络和剪贴板映射的 Windows Sandbox 中，把 `probe.exe`、`probe.py`、同仓 `tests/smoke/working_set_pages.py` 与本案 `run.ps1` 放入只读 `C:\fixture`，将 x64 Python 3.13 放到 `C:\fixture\python`，另提供可写 `C:\results`。使用 `powershell -NoProfile -ExecutionPolicy Bypass -File C:\fixture\run.ps1` 作登录命令。夹具要求来宾账户并在执行结束后关闭来宾。 [原生夹具](probe.cpp) [采样脚本](probe.py) [登录命令](run.ps1)
