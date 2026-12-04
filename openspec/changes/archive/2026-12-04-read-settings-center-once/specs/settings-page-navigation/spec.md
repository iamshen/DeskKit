## ADDED Requirements

### Requirement: 从同一次读取初始化设置窗口
桌匣 SHALL 在每次打开设置中心时用同一份 settings.json 快照读取轻办公和搜索初始值。

#### Scenario: 关闭后更新设置文件再打开
- **WHEN** 设置窗口关闭后磁盘出现新的有效设置
- **THEN** 新窗口读取当前版本并用相同版本显示各初始字段，取消保持文件原样
