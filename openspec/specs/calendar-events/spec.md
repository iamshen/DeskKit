# calendar-events Specification

## Purpose

保存桌面月历的起止时刻、分类和提醒设置，供桌面组件和命令行按时间范围一致地读取跨日与跨月会议，支持重启恢复和便携目录。

## Requirements

### Requirement: 持久化日程并按区间相交查询
DeskKit SHALL 保存标题、起止时刻、提醒方式与提前量、重复规则和颜色，并按半开区间返回重叠日程。

#### Scenario: 月初查询跨月事件
- **WHEN** 用户在月末新建延续到次月的会议并重新打开数据库
- **THEN** 次月查询应返回会议和原提醒设置，恰在月初结束的事件应排除。
