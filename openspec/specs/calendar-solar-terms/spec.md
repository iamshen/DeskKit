# calendar-solar-terms Specification

## Purpose

在月历的节气日期显示相应名称，使用户能够离线查阅香港天文台公布的东八区历表，同时在日期按钮的可访问名称中保留对应的农历日期信息。

## Requirements

### Requirement: 月历标注节气
DeskKit SHALL 按已收录的东八区历表在日期格副行显示节气，保留日期按钮的农历名称，并服从农历显示设置。

#### Scenario: 跨年节气日期
- **WHEN** 用户浏览 2026 或 2027 年的二月
- **THEN** 2026 年 2 月 18 日、2027 年 2 月 19 日分别标注雨水。
