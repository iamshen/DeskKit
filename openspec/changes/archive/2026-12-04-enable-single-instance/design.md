## Context

沿用 PRD 的全局锁名和 [M1 父案设计](../2026-12-04-m1-desktop-host-foundation/design.md)的 `ACTIVATE 1` 请求。主实例的窗口和消息泵将在下游子案接入。

## Decisions

- App 调用 CreateMutexW 创建并持有 `Global\DeskKit_SingleInstance` 至退出。已存在或访问被拒绝的实例不会进入宿主启动流程。
- 在 `DeskKit.Host.<用户 SID>.<会话 ID>` 管道上接收一条 UTF-8 `ACTIVATE 1\n`。管道的所有者和 DACL 均使用发起用户的 SID，客户端核实所有者，双方用 Windows API 核实对端会话 ID。验证请求后先调用宿主唤醒回调，再回复 `OK 1\n`。连接和请求各限制一秒。App 入口以退出码 0 表示取得确认，退出码 2 表示未取得确认。
- 当前启动入口让唤醒回调记录接收事件。后续窗口案可把同一回调交给 UI 消息泵，状态查询案可扩展现有管道。

## Risks / Trade-offs

全局锁会阻止其他登录会话启动，即使当前会话的管道不可达。在 Windows 上，.NET 的 `CurrentUserOnly` 使用当前令牌的 Owner SID，因此这里明确以用户 SID 限制访问。
