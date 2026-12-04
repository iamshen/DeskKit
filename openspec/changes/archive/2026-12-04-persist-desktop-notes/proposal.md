## Why
每张便签需要跨启动保留正文、固定屏幕、位置和原图。现有轻办公数据库已有待办数据，需要按既定 notes 表保存便签，同时支持误删恢复和跨目录同步。
## What Changes
按需读写便签及其位置；图片存入 images/ 并使用相对路径关联。软删除保留数据与图片，恢复时重新显示。
## Capabilities
### New Capabilities
- note-storage
### Modified Capabilities
## Impact
Widgets 的 SQLite 访问与便签存储，Cli 原生数据验收。
