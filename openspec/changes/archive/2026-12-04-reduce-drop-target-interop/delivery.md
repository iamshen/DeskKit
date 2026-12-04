## Commit

- `perf(shell): 减少 OLE 拖放目标注册驻留`

## Evidence

Windows 11 22631 x64、单屏 96 DPI、.NET SDK 11.0.100。App 和 `tests/smoke/ole-file-data` 均完成 win-x64 Native AOT。基线 `d61544a`，候选只改变 stdcall 拖放目标接口桥。沿用 [可见映射格和守护脚本](../2026-12-04-reduce-m2-resident-memory/measure-preview-and-guard.ps1)，持续显示含 12 个临时文件的映射格，保留 OLE 和守护握手，5 秒静置后读取原始工作集。

| 轮次 | 基线宿主 | 候选宿主 | 基线合计 | 候选合计 | 合计减少 |
| --- | ---: | ---: | ---: | ---: | ---: |
| 1 | 18,628,608 B | 18,448,384 B | 22,204,416 B | 22,028,288 B | 176,128 B |
| 2 | 18,620,416 B | 18,501,632 B | 22,200,320 B | 22,081,536 B | 118,784 B |
| 3 | 18,644,992 B | 18,481,152 B | 22,220,800 B | 22,065,152 B | 155,648 B |

候选仍高于 M2 20,000,000 B 门槛 2,028,288–2,081,536 B。正常零格子宿主同时显示 Markdown 便签、待办和月历的单对样本为 26,832,896 → 26,898,432 B，私有提交 15,912,960 → 15,646,720 B；本次未观察到该组合的工作集下降。该场景使用可复跑的 `widget-drawing-idle.py`，未启动守护。

`fence-mapping.ps1` 通过真实目标注册、隐藏撤销、重新显示注册、目录导航。原生 `OleFileData.exe --drop-target` 通过真实 OLE 注册与重复注册失败、接口身份与 E_NOINTERFACE、CF_HDROP 图片、系统 Shell 拷贝/移动/取消及失效目标路径。`note-image-export.py` 通过原图字节与取消。物理 Explorer 拖入需交互桌面，未在此环境执行。

微软的 [RegisterDragDrop 引用约定](https://learn.microsoft.com/en-us/windows/win32/api/ole2/nf-ole2-registerdragdrop) 和 [IDropTarget 接口](https://learn.microsoft.com/en-us/windows/win32/api/oleidl/nn-oleidl-idroptarget) 作为 ABI 与生命周期依据。
