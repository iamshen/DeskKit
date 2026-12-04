# 动态挂载透明宿主
提案名称：2026-12-04-mount-desktop-host
创建日期：2026-12-04
## Why
父案 1.5 需要在已知 Explorer 图标层与壁纸之间创建可销毁的自有宿主。
## What Changes
启动时动态验证 Shell 进程、图标视图与父窗口，创建透明子窗口并运行消息泵。未知层级安全退出。
## Capabilities
desktop-mount
## Impact
Host、App 和 Windows 交互冒烟。
