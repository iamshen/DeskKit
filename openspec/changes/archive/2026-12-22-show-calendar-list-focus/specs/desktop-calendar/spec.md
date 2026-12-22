## ADDED Requirements

### Requirement: 日程列表的独立键盘焦点
桌面日历 SHALL 在当日日程和近期列表显示独立于选中状态的键盘焦点。

#### Scenario: 用 Tab 访问日程
- **WHEN** 用户用 Tab 进入、离开日程列表，包含空近期列表
- **THEN** 列表焦点行有独立轮廓，空列表有区域轮廓；离开后轮廓消失，已有选择仍保留
