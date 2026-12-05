## ADDED Requirements

### Requirement: 单张便签按标识读取

打开一张未在窗口中显示的便签时，DeskKit SHALL 用便签主键读取符合条件的记录。点查 SHALL 与全量读取采用同一字段映射。

#### Scenario: 根据当前动作打开一条记录
- **WHEN** 新建、搜索定位或恢复得到一个活跃便签 ID
- **THEN** 打开对应便签，并按持久化内容恢复正文、图片清单与外观

#### Scenario: 已删除或缺失的记录
- **WHEN** 单张读取收到已删除或缺失的 ID
- **THEN** 返回无记录
