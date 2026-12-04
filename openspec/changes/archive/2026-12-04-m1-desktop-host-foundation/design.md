# M1 宿主设计（主控已审阅）

1. AppController 以 CreateMutexW 获取 Global\DeskKit_SingleInstance，持有至退出。ERROR_ALREADY_EXISTS 时走同会话 ACTIVATE 请求并退出；跨会话不可达则报告已有实例。Core.PathResolver 从 AppContext.BaseDirectory 探测 portable.flag，返回数据与缓存绝对路径；不可写时提示并停止接管。
2. ConflictDetector 在改动 Shell 前枚举当前会话进程。四类产品以已核实的进程名和文件产品信息匹配；仅 kdesktop 已有原稿名称，剩余名单需在实机采证。建议默认提示冲突并退出，不结束第三方进程。
3. DesktopManager 用 EnumWindows / EnumChildWindows 定位 SHELLDLL_DefView，以 GetParent 核实 Progman 或 WorkerW，复核同级壁纸层。仅在必要时用 SendMessageTimeoutW 请求 Progman 刷新 WorkerW，再重新枚举。CreateWindowExW 建无边框透明底板，验证父层、壁纸与图标关系后挂载。未知拓扑保留原生桌面；Explorer 重启后作废旧 HWND 并重新探测。
4. HostWindow 对自身设置 WS_EX_TOOLWINDOW，清除 WS_EX_APPWINDOW。在 WM_WINDOWPOSCHANGING 处理 WINDOWPOS，正常挂载期指定 HWND_BOTTOM、清除 SWP_NOZORDER 与意外 SWP_HIDEWINDOW；显式关闭时放行。实际遮挡关系需在 Win11 24H2+ 测试，记录 Win+D、锁屏和 Explorer 重建前后结果。
5. 创建 HWND 前由清单启用 PerMonitorV2。逻辑尺寸以 96 DPI 保存；按 GetDpiForWindow 换算，WM_DPICHANGED 应用建议矩形，WM_DISPLAYCHANGE 重算工作区并夹紧窗口。
6. TrayIcon 使用 Shell_NotifyIconW 添加、更新和删除图标；TaskbarCreated 后重新注册。托盘提供重启桌面图标及退出，退出依次停止接管、恢复、释放窗口与互斥锁。
7. IconRecovery 用 SHGetSetSettings（SHELLSTATE、SSF_HIDEICONS）读取原始状态，先持久记录本会话所有权与快照，启动独立恢复进程并确认已监视宿主进程句柄，再修改设置和限时广播 WM_SETTINGCHANGE。恢复进程在宿主退出时检查所有权并幂等恢复，验证后清除记录；重启时补偿未完成恢复。启动守护失败时保持原状。需确认原本已隐藏时保留用户偏好，以及守护进程计入内存预算。
8. 建议采用按用户 SID 与会话隔离的 Named Pipe，限制当前用户。客户端发送单行 UTF-8 “PING 1”，响应单行 JSON，含 version、hwnd（十六进制字符串）、parentClass、isWindow、bottomLayer。服务端实时查询窗口关系；CLI 仅在有效且处于目标层时退出 0，离线/超时 2、异常层级或协议错误 3。连接和读取各限 1 秒。ACTIVATE 1 仅唤醒已有实例。

2026-12-04 主控依据用户授权采用上述 Named Pipe 协议、未知层级与冲突安全退出、按原偏好恢复及跨会话全局互斥。守护进程计入实测内存；各子案的通过情况以父案 tasks.md 和链接的实际验收记录为准。
