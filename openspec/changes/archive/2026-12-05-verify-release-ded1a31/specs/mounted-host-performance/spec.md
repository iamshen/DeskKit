## ADDED Requirements

### Requirement: 成对安装的逐轮发布判定
DeskKit SHALL 对同一待发布 MSI 的每轮文本和图片四窗测量分别判定已规定的性能及功能门槛。

#### Scenario: 部分轮次超出既有门槛
- **WHEN** 完成同包的图文四窗、原生刷新、正常与强杀恢复和图片重开
- **THEN** 保留每轮原始合计及各门槛结果，存在超限时记录该版未通过签核
