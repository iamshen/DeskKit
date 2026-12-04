## Context
PRD §3.2、设计令牌与 schema 的 view_mode、icon_size_override、sort_by、sort_order。
## Decisions
文件信息从当前目录快照取得。按键相同的条目始终按名称和完整路径排序，保证重启、目录变更和按列倒序后的稳定性。修改外观属性时保留其他格子及布局未知字段。
## Risks / Trade-offs
大目录避免在每次绘制时重新访问磁盘；在临时目录用不同大小、时间和扩展名的真实文件验证。
