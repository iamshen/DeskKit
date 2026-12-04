## ADDED Requirements

### Requirement: 编辑便签列表与清单
便签 SHALL 支持无序、有序列表和可勾选的 Markdown 清单。

#### Scenario: 多行生成清单
- **WHEN** 用户对所选行应用清单并切换勾选
- **THEN** 每行保留正文及缩进，勾选状态随正文持久化。
