## ADDED Requirements
### Requirement: 同路径替换后刷新图标
映射格 SHALL 在可见项的类型或已枚举文件元数据变化后重新取得 Shell 图标。
#### Scenario: 同名目录替换文件
- **WHEN** 同一防抖批次中一个可见文件被同名目录替换
- **THEN** 格子显示重新读取的目录图标，过期请求不得覆盖它
