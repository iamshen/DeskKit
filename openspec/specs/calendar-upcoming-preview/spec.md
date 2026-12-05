# calendar-upcoming-preview Specification

## Purpose

让 DeskKit 用户在紧凑的月历窗口快速预览近期日程和将到期的未完成任务，并可收起该范围以专注查看选中日期。

## Requirements

### Requirement: 折叠式近期预览
DeskKit SHALL 在月历底部提供可展开和收起的近期日程及待办预览。

#### Scenario: 展开预览并切换日期
- **WHEN** 用户展开近期区域并选择另一日
- **THEN** 近期区域继续以当前本地时间显示未来七天的有效日程实例及未完成到期待办，按时间顺序展示；普通日程列表仍跟随选中日期

### Requirement: 收起时释放近期列表行
月历 SHALL 在成功收起近期列表后释放其原生控件中的行。

#### Scenario: 大列表收起后数据变化
- **WHEN** 收起已加载的列表，在收起期间修改近期数据并重新展开
- **THEN** 收起时控件行数为零，再展开时显示最新全部行，顺序、里程碑与键盘操作保持可用。
