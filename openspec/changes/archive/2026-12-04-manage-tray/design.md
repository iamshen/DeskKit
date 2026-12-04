## Context
挂载成功后在 UI 消息线程中注册托盘。系统菜单通过鼠标或键盘上下文操作触发。
## Decisions
使用独立隐藏顶层窗口接收 TaskbarCreated。菜单“重启桌面图标”先结束本轮宿主生命周期，再重新挂载，让图标恢复与接管可在同一流程重用。退出与重启均通过 WM_CLOSE。删除托盘项后销毁通知窗。
## Risks / Trade-offs
实测可通过 Shell_NotifyIconGetRect 核对注册和删除，通过消息派发测试相同菜单动作，人工菜单显示另行记录。
