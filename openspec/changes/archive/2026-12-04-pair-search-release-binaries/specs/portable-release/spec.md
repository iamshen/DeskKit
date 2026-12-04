## ADDED Requirements

### Requirement: 搜索冒烟使用配套便携程序
DeskKit 的搜索冒烟 SHALL 优先使用指定宿主同目录的发布 CLI 创建测试资料。

#### Scenario: 使用解压便携包
- **WHEN** 指定包中的宿主且同目录存在 CLI
- **THEN** 以同包 CLI 填充临时资料并在指定宿主执行查询。
