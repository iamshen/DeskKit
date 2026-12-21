## ADDED Requirements

### Requirement: 系统最近文档输出编码

读取器 SHALL 保持 UTF-8 JSON 协议和原始路径。

#### Scenario: 无控制台程序读取 Unicode 路径

- **WHEN** 读取系统 Recent 中含非 ASCII 字符的快捷方式目标
- **THEN** 搜索返回完整目标，重复读取不遗留额外管道
