## ADDED Requirements

### Requirement: Explorer 展开已启用的桌面级联
DeskKit SHALL 注册 Explorer 能够展开的桌面菜单级联，并在同一路径启动时修复此前缺少级联链接的启用注册。

#### Scenario: 已有注册只显示顶层标签
- **WHEN** Windows 注册包含正确的 DeskKit 按用户动词但缺少级联链接，用户再次从同一路径启动 DeskKit
- **THEN** Explorer 展开该级联后可以选择现有命令
