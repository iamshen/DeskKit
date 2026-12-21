# everything-file-search Specification

## Purpose

让桌匣快捷搜索优先通过当前桌面运行的 Everything 获取文件结果，在外部查询不可用时及时回到用户配置范围内的内置索引。

## Requirements

### Requirement: 优先查询 Everything 并自动降级

桌匣 SHALL 对文件搜索优先使用可用的本机 Everything IPC，并在查询失败、超时或手动关闭后使用内置 SQLite FTS5。

#### Scenario: 本机 Everything 正常运行
- **WHEN** 用户输入文件查询且允许使用 Everything
- **THEN** 面板显示其匹配结果，并保持文件路径动作可用

#### Scenario: 本机 Everything 不可用或关闭
- **WHEN** Everything 不可用、超时或用户关闭联动
- **THEN** 面板自动使用内置配置目录的文件索引

### Requirement: 正式宿主搜索验证
搜索验证 SHALL 区分便携宿主和隔离预览的缓存根。

#### Scenario: 无参数便携启动
- **WHEN** 运行真实 Everything 并从热键消息打开搜索
- **THEN** 唯一临时文件命中且不存在的文件返回空，便携缓存未创建降级索引
