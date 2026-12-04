# local-file-search Specification

## Purpose

让用户使用桌匣快捷搜索找到配置目录中的文件或文件夹，并从结果使用系统默认程序打开文件、在资源管理器定位或复制完整路径。

## Requirements

### Requirement: 搜索本机范围内的文件和文件夹

桌匣 SHALL 以后台 SQLite FTS5 文件名索引提供搜索结果，并在面板关闭时取消未提交的扫描。

#### Scenario: 查询配置目录
- **WHEN** 用户输入名称并切换到文件分组
- **THEN** 面板查找配置根中的文件和文件夹，后续打开时按当前目录结果增量更新索引

#### Scenario: 操作选中的路径
- **WHEN** 用户对选中路径按 Enter、Ctrl+Enter 或 Ctrl+C
- **THEN** 桌匣分别打开该项、在父目录定位该项或复制完整路径
