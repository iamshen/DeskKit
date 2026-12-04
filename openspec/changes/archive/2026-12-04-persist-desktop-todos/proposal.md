## Why
桌面待办需要在产品多次启动之间保留清单和勾选状态，并与 PRD 规定的本地轻办公数据库共享路径。原生发布中的 SQLite 依赖需要用实际读写验证。
## What Changes
实现按需打开 deskkit.db 的待办存储，支持新增、按清单读取、完成和恢复未完成，在隔离数据目录通过 CLI 验收。
## Capabilities
### New Capabilities
- todo-storage
### Modified Capabilities
## Impact
Widgets、Cli、正式待办数据表。
