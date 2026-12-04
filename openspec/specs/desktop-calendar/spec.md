# desktop-calendar Specification

## Purpose

从托盘按需创建月历，结合农历和系统日期定位今天，在可使用键盘切换的月视图中浏览跨日、跨月日程，并在关闭窗口后释放渲染和窗口资源。

## Requirements

### Requirement: 浏览月历和所选日期日程
DeskKit SHALL 提供按需创建的桌面月历，显示农历、今日标记和所选日期内相交的日程，可翻月并返回今天。

#### Scenario: 跨月会议
- **WHEN** 用户选择跨月会议延续到的日期
- **THEN** 月历显示该会议，关闭窗口再从托盘打开时仍可查询。
