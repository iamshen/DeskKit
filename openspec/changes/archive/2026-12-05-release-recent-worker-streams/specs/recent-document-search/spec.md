## ADDED Requirements

### Requirement: 最近文档读取的管道生命周期
DeskKit SHALL 在每次 Recent 读取请求结束时释放宿主的重定向输入和输出管道。

#### Scenario: 重复查询和结束读取
- **WHEN** 搜索窗口多次打开关闭，前一读取完成、失败、超时或取消
- **THEN** 前一读取器的管道不随轮次在宿主保留，系统 Recent 与本地历史仍按原规则合并。
