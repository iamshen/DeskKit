## ADDED Requirements

### Requirement: 长期开启月历保持日期标记有效
DeskKit SHALL 在本地午夜及收到系统校时通知时更新月历今日标记和已展开的近期列表。

#### Scenario: 浏览其他日期时遇到日期变化
- **WHEN** 窗口已打开且用户已选中另一天
- **THEN** 窗口重新生成日期可访问名称和今日标记，保留所选日期。
