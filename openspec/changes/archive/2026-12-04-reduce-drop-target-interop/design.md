## Context

应用目前用通用托管 COM 包装把内部处理器转换为 OLE 的 IDropTarget。Windows 必须继续调用该接口并负责目标注册。

## Decisions

仅将拖放目标接口实现移至固定 Win32 ABI。接口支持 IUnknown 与 IDropTarget，注册调用持有 Windows 引用，撤销按原流程归还。处理器和 OLE Shell 数据保持原有代码路径。前后工作集没有可重复下降时保留生产实现。

## Goals / Non-Goals

- 保持真实 OLE 注册、传输、取消、失效与回收，并同口径量化差额。
