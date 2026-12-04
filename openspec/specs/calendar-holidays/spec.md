# calendar-holidays Specification

## Purpose

根据国务院办公厅年度通知在离线月历中标注放假和调休上班日期，使用文字和对应语义色区分休息和工作安排，让用户可以据此选择会议或其他日程日期。

## Requirements

### Requirement: 按年度通知显示放假与调休角标
DeskKit SHALL 在月历按已收录的 2026、2027 年官方通知分别标注休和班，普通日期无角标，日期按钮提供相应的文字名称。

#### Scenario: 国庆后调休
- **WHEN** 用户查看 2026 年 10 月
- **THEN** 1 至 7 日标休，10 日标班，8 日无角标。
