## Why
宿主预览和原生恢复守护的静置合计三次达到 29.07–30.40 MB。其中约 11 MB 来自几乎一直在等待宿主退出的守护；需要在保留握手和所有权校验的同时减少等待阶段的驻留开销。
## What Changes
发布版随附只等待宿主生命周期的轻量 Windows 原生助手。异常退出后按需启动现有 AOT 恢复入口。保持正常释放、所有权检查和下次启动修复语义。
## Capabilities
### New Capabilities
### Modified Capabilities
- desktop-icon-recovery
## Impact
Host 恢复进程、App 的 Windows 原生发布、恢复与内存测试。
