## Why

Windows 的映射格通过标准 OLE 接收入站文件。当前拖放目标注册加载通用的托管 COM 包装，需辨认并减少这部分与系统 OLE 本身无关的常驻成本。

## What Changes

- 对照精简拖放目标接口边界，保持 Windows OLE 原生注册和目标语义。
- 用相同的可见映射格、守护握手和原始工作集进行交错对照。
- 关联 [M2 活动性能案](../2026-12-04-release-host-idle-resources/tasks.md)。

## Capabilities

### Modified Capabilities

- `fence-mapping-navigation`：映射格入站拖放的等效原生边界。

## Impact

- Shell 的拖放目标桥接及原生回归。保持便签文件拖入和 Shell 拷贝、移动。
