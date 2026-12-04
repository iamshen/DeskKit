# desktop-todo-recurrence Specification

## Purpose

让 DeskKit 在每天、工作日或每周再次呈现周期性待办，保留原次完成记录，并且让用户在同一清单继续处理未来的任务实例。

## Requirements

### Requirement: 按本地截止时间重复待办
DeskKit SHALL 支持设置不重复、每天、工作日及每周重复，并要求重复任务有截止时间。

#### Scenario: 完成重复待办
- **WHEN** 用户完成有重复规则的待办
- **THEN** 同一原次记为完成，在原清单按相同正文和优先级生成一个下一次未来待办
- **AND** 每周保留原星期，工作日跳过周六和周日，未补造错过的过去任务

#### Scenario: 恢复完成后再勾选
- **WHEN** 用户恢复已完成的重复待办，再次完成同一次任务
- **THEN** 已生成的下一次待办保持一份，重启后仍然成立
