## Context

沿用 [M1 父案设计](../2026-12-04-m1-desktop-host-foundation/design.md)及 [单实例规格](../../../specs/desktop-single-instance/spec.md)。使用原有按用户 SID 和登录会话隔离的本地管道。

## Decisions

- 一次连接处理一行 UTF-8 请求。`ACTIVATE 1` 保持原回执。`PING 1` 返回 `version`、`hwnd`（十六进制字符串）、`parentClass`、`isWindow`、`bottomLayer`，以 LF 结束。Core 为协议和 JSON 提供共享实现。
- 宿主发布当前挂载窗口的句柄，每次请求从 Win32 重新核对窗口所属进程、可见性和桌面拓扑，包括实际父窗口、图标层和可识别的同级壁纸层；销毁时清除已发布句柄。
- CLI 仅在窗口有效且层级满足要求时返回 0。无连接、无应答或超时返回 2；收到异常窗口状态或无效协议返回 3。连接与请求处理各限一秒，单行读取至多 1024 字节。

## Risks / Trade-offs

Explorer 可能在查询时重建窗口。此时快照可以返回异常，后续调用将重新检查当前窗口及层级。
