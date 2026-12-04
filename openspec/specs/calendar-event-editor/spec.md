# calendar-event-editor Specification

## Purpose

用户从月历日期录入有标题、起止时间、提醒方式、提前量、重复规则和颜色分类的日程，保存后立即刷新所选日期并支持重启后再次查看。

## Requirements

### Requirement: 从月历录入日程
DeskKit SHALL 允许双击日期或按 Enter 输入标题、起止时间、提醒方式及提前量、重复与颜色，保存后刷新日程并在重启后读回。

#### Scenario: 保存跨午夜会议
- **WHEN** 用户在月历输入起止跨午夜的会议并保存
- **THEN** 两天均可读回该日程，取消和无效输入不写入。
