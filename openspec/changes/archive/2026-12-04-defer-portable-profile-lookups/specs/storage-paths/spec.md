## ADDED Requirements

### Requirement: 便携初始化不依赖 Windows 用户配置目录

当便携标记存在时，DeskKit SHALL 以程序目录解析、创建并验证本地数据及缓存目录，便携路径的可写性检查 SHALL 独立于 Windows 用户配置目录。

#### Scenario: 用户配置目录不可访问

- **WHEN** 便携标记存在且系统用户配置路径无法解析
- **THEN** DeskKit 仍可以验证程序同目录的 data 与 cache 启动
