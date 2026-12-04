# fence-refresh-latency Specification

## Purpose

让 DeskKit 映射格子在文件出现或删除时及时更新可操作内容，并保持图标适配 Windows Shell 和目录监听的批处理机制。

## Requirements

### Requirement: 文件变化在格子中可见

DeskKit SHALL 在映射目录的文件创建和删除后 200 ms 内更新对应格子的可见文件内容。

#### Scenario: 文件出现和移除

- **WHEN** 监听中的目录新增文件或删除已显示文件
- **THEN** 窗口显示新增文件名或移除对应条目，并保留目录事件批处理
- **AND** Windows 图标到达后补齐仍然存在的可见条目

### Requirement: 同路径替换后刷新图标
映射格 SHALL 在可见项的类型或已枚举文件元数据变化后重新取得 Shell 图标。
#### Scenario: 同名目录替换文件
- **WHEN** 同一防抖批次中一个可见文件被同名目录替换
- **THEN** 格子显示重新读取的目录图标，过期请求不得覆盖它

### Requirement: 刷新目录时保留文件选择
格子 SHALL 在当前目录快照更新后保留仍然存在的选中路径。
#### Scenario: 新项目改变排序
- **WHEN** 其他文件的变化使选中文件移至新的排序位置
- **THEN** 选中外观与键盘菜单继续指向该文件；该路径消失时清空选择
