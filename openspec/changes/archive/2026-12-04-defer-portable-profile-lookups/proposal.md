## Why

便携启动根据程序旁的标记直接选用 data 和 cache，现有入口仍提前调用 Windows 配置目录查询，给首个可用窗口增加无关 Shell 路径和驻留。

## What Changes

- 按文件标记先决定便携模式，只在常规模式解析 Windows 用户配置目录。
- 保留目录可写性校验，复验正式宿主首次静置和常规路径。
- 关联 [M5 组合测量](../archive/2026-12-04-measure-m5-mounted-host/tasks.md)。

## Capabilities

### Modified Capabilities

- `storage-paths`：便携模式不读取用户配置目录。

## Impact

- Core 路径初始化及 App/CLI 正常调用，配置文件格式不变。
