## Context
PRD §3.2 与设计令牌要求折叠后标题栏高 32 DIP，边缘细条宽 4 DIP，悬停展开等待 120 ms。
## Decisions
手动折叠持久化，鼠标触发的暂时收起只影响本次呈现。标题菜单提供独立的自动折叠和贴边隐藏开关，并可选择 250、500 或 1000 ms 的离开延迟。双击只命中 32 DIP 标题范围，标签标题条使用独立命中区域。

窗口区域剪裁把细条留在当前显示器工作区内。Direct2D 使用当前主题绘制细条，使透明度为 0 的格子仍可触达。恢复时解除裁剪，销毁窗口时取消计时器和区域。[Win32 Window Features](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features) [SetWindowRgn](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowrgn)
## Risks / Trade-offs
通过读取实际窗口区域、尺寸及保存字段验证。裸预览使用临时目录和独立 HWND。
