## Context

当前文件结果来自本地 SQLite FTS5。Everything 已有本地 Windows IPC 协议，公开 SDK 定义 Unicode 查询、接收窗口和结果布局。[voidtools IPC](https://www.voidtools.com/support/everything/sdk/ipc/)

## Decisions

- 默认优先本机运行的 Everything 1.4+。搜索框查询按普通文字转义，仅发送只读查询；遵循用户明确的 `search.prefer_everything`。预览需要显式开启，以便使用隔离测试文件。
- IPC 在后台独立接收窗口处理，以快速超时约束不可用、无回执或无效回执。窗口随查询结束销毁，搜索文字或类别变更丢弃旧回执。
- 服务缺席、索引未就绪、查询失败、超时或用户关闭 Everything 时，启动或复用内置配置目录 FTS5。第三方正常回零时显示无结果。便签、待办、应用和最近文档不经外部进程。

## Risks / Trade-offs

索引范围由运行中的 Everything 自己决定。已运行实例可直接使用；产品不安装服务、不改其现有索引范围。
