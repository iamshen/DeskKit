# widget-suite Specification

## Purpose

将 DeskKit 的图片便签、待办、月历、提醒和同步目录纳入统一的实际桌面验收，保留每项子案与运行环境的证据，并记录剩余实现。

## Requirements

### Requirement: 桌面轻办公套件的集成验收
DeskKit SHALL 提供图片便签、待办、月历、定时提醒及轻办公目录同步，并从 Native AOT 产品入口核对其持久化与实机行为。

#### Scenario: 便签在桌面重启恢复
- **WHEN** 用户在受支持的 Windows 交互桌面粘贴截图并将便签固定在副屏后重启
- **THEN** 应用在对应显示器恢复便签位置及完整原图，桌面宿主退出和异常后可恢复原生桌面

#### Scenario: 轻办公本地数据跨重启
- **WHEN** 用户编辑待办或日程、保存便签或接收无冲突的同步快照
- **THEN** DeskKit 从正式入口保存或恢复相关数据，并保留需要独立核对的兼容性与性能证据
