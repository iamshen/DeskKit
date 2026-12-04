## Context
原生图标已由 M1 租约隐藏。桌面空白一般由 Explorer 接收点击，DeskKit 自有透明底板不应夺取系统桌面菜单或拖放。
## Decisions
App 在已接管的会话窗口注册鼠标原始输入，只在系统消息坐标实际命中已核实的 Explorer 桌面层时识别左键双击，使用系统双击时间和容差。只更新当前格子 HWND 的可见性，保留磁盘布局和用户 Shell 偏好。
## Risks / Trade-offs
不安装全局钩子，不修改 Explorer 进程。独立测试窗口用于验证点击筛选、系统双击参数和隐藏后恢复。接口依据见 Microsoft Learn 的 RegisterRawInputDevices 与 RAWMOUSE。
