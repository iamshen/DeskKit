## Why
在绘制格子前验证宿主可稳定挂入 Windows 桌面，并在崩溃后归还桌面控制权。
## What Changes
M1 提供透明宿主、单实例、路径、冲突检测、DPI、托盘、安全恢复和本地诊断。M2 的格子与文件监听、M3 的分类与 Shell 集成、M4 的轻办公与持久化、M5 的搜索与发行均另立提案。
## Capabilities
新增 desktop-host-foundation。Stage 0 仅验证构建入口。
## Impact
涉及 Core、Host、App、Cli。主要风险是未公开窗口树变化、Shell 设置跨进程生效、强杀跳过清理，以及不同登录会话争用全局互斥锁。
