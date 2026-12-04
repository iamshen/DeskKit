# widget-sync-watch Specification

## Purpose

让 DeskKit 在运行时监控已配置的本地快照目录，发现其他设备投递的文件，并在安全的重启边界自动采用无冲突的轻办公数据版本。

## Requirements

### Requirement: 监听并登记无冲突的新快照
DeskKit SHALL 监听已配置的轻办公快照目录，在收到无冲突的新快照后自动登记导入。

#### Scenario: 另一台电脑发布更新
- **WHEN** DeskKit 运行时在配置目录收到新快照且本机自上次同步以来无修改
- **THEN** DeskKit 保留运行中的组件状态，在下次启动自动校验并导入新版本

#### Scenario: 本机有修改或目录已变更
- **WHEN** 本机编辑导致版本分歧，或用户更改已配置同步目录
- **THEN** DeskKit 保留现有数据，旧目录的后续文件事件不会登记导入
