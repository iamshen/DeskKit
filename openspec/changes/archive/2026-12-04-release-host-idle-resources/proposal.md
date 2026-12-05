# 定位启用 OLE 后的宿主和守护驻留

提案名称：2026-12-04-release-host-idle-resources
创建日期：2026-12-04

## Why
映射格新增标准 OLE 注册后，宿主与守护可见组合在同一口径下升到约 22 MB。需要区分实际可释放资源和持续提供交互所需的 Windows 驻留，保留原生拖放和界面功能，同时复验 M2 的 20 MB 指标。

## What Changes
以原样本和原始工作集口径交替实测使用范围相同的发布产物，检查 COM、窗口合成、代码热页和守护微核。仅采用能通过可见行为回归的实质减量。

## Capabilities
desktop-fence-rendering：可见 M2 组合和映射格资源归因。

## Impact
原生宿主、Windows 模块和守护进程。
