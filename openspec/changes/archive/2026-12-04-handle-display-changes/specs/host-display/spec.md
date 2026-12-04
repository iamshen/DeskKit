## ADDED Requirements
### Requirement: 保持桌面底层与尺寸
宿主 SHALL 在显示状态变化后保持底层位置并按物理客户区重新布局。
#### Scenario: 显示桌面
- **WHEN** 用户触发 Win+D 或系统请求调整宿主 Z 序
- **THEN** 底板仍可见并处于图标视图下
#### Scenario: 显示器变化
- **WHEN** 桌面工作区或 DPI 发生变化
- **THEN** 底板大小和位置与桌面父层一致
