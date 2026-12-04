## ADDED Requirements
### Requirement: 本地多张便签
DeskKit SHALL 在本地轻办公数据库持久化独立便签的正文、显示器、窗口位置及图片相对路径。
#### Scenario: 重开及恢复
- **WHEN** 用户保存便签、关联原图、移入回收站后恢复，并重新打开数据目录
- **THEN** 正文、位置及原图内容可读回，其他便签与待办不受影响
