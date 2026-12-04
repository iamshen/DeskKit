## ADDED Requirements

### Requirement: 可视化配置文件索引范围
DeskKit SHALL 在设置中心提供本机目录列表编辑，保存后用于下次本地文件检索，清空列表后清除过期的本地文件索引记录。

#### Scenario: 移除目录
- **WHEN** 用户移除原目录并重新打开搜索
- **THEN** 本地结果不再包含该目录中的文件。
