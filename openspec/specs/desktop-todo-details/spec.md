# desktop-todo-details Specification

## Purpose

让 DeskKit 用户给待办设置期限和优先级，在列表中看见临近或超期的待办，并可从原生属性窗口更正正文或清除截止时间。

## Requirements

### Requirement: 编辑待办详情
DeskKit SHALL 在待办面板支持编辑任务正文、普通至高优先级及可选本地截止时间。

#### Scenario: 修改并重开
- **WHEN** 用户修改优先级和截止时间，保存后重新打开应用
- **THEN** 任务仍位于原清单，保持原完成状态，优先级和截止时间正确显示且可由辅助技术读取

#### Scenario: 清除截止时间
- **WHEN** 用户清空截止时间并保存
- **THEN** 不再显示截止时间，该任务不计入今日到期筛选
