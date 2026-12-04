## ADDED Requirements

### Requirement: 配置桌面空白双击
DeskKit SHALL 提供开关，控制在桌面空白处双击能否切换图标可见性，并在保存后应用和持久化。

#### Scenario: 关闭或重新启用
- **WHEN** 用户保存修改后的设置
- **THEN** 当前宿主更新该操作的输入监听，下次启动沿用所选值
