## Context

M2 的原生格子宿主和图标恢复守护曾在隔离组合中占用约 22.7 MB。使用同一发布入口和样本追踪宿主、守护工作集与驻留映像。

## Decisions

- 托盘按次解析和释放 Windows Shell 导出函数。托盘注册、Explorer 重建托盘后重注册及注销沿用同一系统接口。
- .NET 全球化使用 Windows NLS，保留 Unicode 路径与系统本地化。Shell 图标 IPC 在后台任务内依次写完整请求并读取响应，Shell 与 WIC 仍由短生命周期子进程处理。
- 原生守护直接进入 Win32 等待路径，维持 Ready、Released、PID、创建时间与恢复派发协议；保留 MSVC 安全 Cookie 和 CFG。[MSVC 自定义入口的 Cookie 初始化](https://learn.microsoft.com/en-us/cpp/c-runtime-library/reference/security-init-cookie?view=msvc-170)
- 用同一隔离组合脚本交替采集变更前后两个发布包的进程工作集。样本包含 12 个文件、真实格子、托盘和原生守护，使用临时布局和恢复令牌。恢复守护确认后，脚本删除测试快照再进入静置，桌面图标设置未变更。

## Risks / Trade-offs

- 目录选择器依赖宿主入口 STA。MTA 对照虽降低驻留，但实测系统目录对话框返回 0x80010106，于是保留 STA。
- 隔离组合用于同口径测量，完整桌面接管的组合驻留与 M2 的产品预算仍需单独验收。
