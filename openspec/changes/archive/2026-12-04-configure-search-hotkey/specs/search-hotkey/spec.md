## ADDED Requirements

### Requirement: 配置全局搜索组合键
DeskKit SHALL 使用保存的搜索热键注册 Windows 全局快捷键，默认 Alt+X；无法注册新键或写入配置时旧键保持有效。

#### Scenario: 新键已被占用
- **WHEN** 用户保存其他程序占用的组合键
- **THEN** 设置窗口报告冲突，保留旧热键及布局中的原有配置。
