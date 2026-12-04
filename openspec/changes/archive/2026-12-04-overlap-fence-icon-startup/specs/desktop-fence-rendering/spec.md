## ADDED Requirements

### Requirement: 首次可见帧的 Shell 图标

DeskKit SHALL 在首个画面提交可读取的正常 Shell 图标和名称，验收 SHALL 覆盖可见文件首帧、空白及折叠窗口，以及多个同时显示的格子。

#### Scenario: 空白或折叠格子
- **WHEN** 格子没有可以显示文件图标的区域或项目
- **THEN** 首帧无需启动图标读取进程

#### Scenario: 格子有可见文件
- **WHEN** 格子完成初次显示
- **THEN** 第一帧包含真实 Shell 图标和名称，图标读取器保留原空闲退出行为
