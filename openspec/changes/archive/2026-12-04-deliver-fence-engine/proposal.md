# 交付格子与目录监听引擎
提案名称：2026-12-04-deliver-fence-engine
创建日期：2026-12-04
## Why
桌面宿主已经能够挂载和恢复原生桌面。用户需要在宿主内看到实际文件，通过格子管理文件视图，并能在下次启动时恢复布局和映射文件夹。
## What Changes
按独立子案完成目录枚举与监听、布局存储、原生渲染、位置及视图操作，最终在集成产品内验收。
## Capabilities
fence-engine
## Impact
Core、Shell、Host、App、Cli 以及隔离目录冒烟。
