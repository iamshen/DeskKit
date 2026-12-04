# everything-provider-settings Specification

## Purpose

允许用户通过设置中心选择文件搜索数据源的优先级。桌匣保存所选偏好，在下次打开快捷搜索和程序重启后应用它，并保留其他设置字段。

## Requirements

### Requirement: 持久化 Everything 优先联动选择

桌匣 SHALL 在设置中心提供可开启或关闭的 Everything 优先联动复选框，并保存用户选择。

#### Scenario: 保存联动选择
- **WHEN** 用户修改 Everything 联动偏好并保存
- **THEN** 下次打开文件搜索使用新偏好，重新启动后保留该值和其他配置
