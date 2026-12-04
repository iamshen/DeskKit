# calendar-recurrence Specification

## Purpose

为月历和命令行的区间查询提供每天、每周、每月和每年重复的实例，尊重初次事件的本地日期和时间、事件时长和日期区间的两端边界。

## Requirements

### Requirement: 按本地日期产生重复实例
DeskKit SHALL 以首次日程为锚点，返回与查询区间相交的每日、每周、每月或每年日程实例，跳过不存在的对应日期。

#### Scenario: 月末会议
- **WHEN** 一月三十一日的每月会议在二月和三月分别被查询
- **THEN** 二月跳过，三月三十一日显示会议并保留提醒与分类。
