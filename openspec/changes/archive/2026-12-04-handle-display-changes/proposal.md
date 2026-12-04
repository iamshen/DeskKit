# 保持宿主层级和显示区域
提案名称：2026-12-04-handle-display-changes
创建日期：2026-12-04
## Why
父案要求桌面底板经过显示桌面、锁屏解锁和显示器重配置后仍处于图标层下方，并适应变化后的桌面尺寸。系统可能在运行中要求隐藏窗口或修改其位置。
## What Changes
仅处理自有 HWND 的位置和 DPI 消息，隐藏顶层通知窗接收系统显示广播，按父层物理客户区更新底板。
## Capabilities
host-display
## Impact
Host/Desktop 与显示实机冒烟。
