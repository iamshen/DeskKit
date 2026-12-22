## ADDED Requirements

### Requirement: 可执行文件签名元数据
公测构建 SHALL 确保 DeskKit、CLI、Guard 三个程序的产品名均为 DeskKit，产品版本完整一致，文件版本符合公测映射。

#### Scenario: 元数据不符
- **WHEN** 任一程序缺少或误填上述字段
- **THEN** 打包检查失败且不继续发布。
