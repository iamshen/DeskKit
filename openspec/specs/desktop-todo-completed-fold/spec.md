# desktop-todo-completed-fold Specification

## Purpose

让 DeskKit 用户在设置中心选择是否自动折叠已完成任务，在待办面板继续查看和恢复完成项，并在应用重启后沿用所选行为。

## Requirements

### Requirement: 设置待办完成组的自动折叠
DeskKit SHALL 提供持久化的完成项自动折叠选项及原生展开入口，默认保留已有任务顺序。

#### Scenario: 启用后查看完成项
- **WHEN** 用户启用自动折叠并勾选待办
- **THEN** 已完成任务默认折叠，可展开完成组或使用已完成筛选查看，重启后仍沿用设置

#### Scenario: 搜索定位完成项
- **WHEN** 用户从快捷搜索打开已完成任务
- **THEN** 待办面板自动展开当前可见组并选中该任务

### Requirement: 折叠筛选一致性
DeskKit SHALL 在自动折叠时以同一数据快照完整显示未完成项和准确的已完成计数。

#### Scenario: 更换筛选或完成状态
- **WHEN** 用户查看全部、今日或指定清单，或在折叠时编辑数据
- **THEN** 完成组计数与显示行遵循同一筛选。搜索定位属于此组的完成项时展开并选中该行。
