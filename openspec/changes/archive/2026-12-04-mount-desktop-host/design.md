## Context
Win11 22631 本机只读枚举显示 Progman 直接包含 SHELLDLL_DefView，后者包含 SysListView32。
## Decisions
从 GetShellWindow 核对 Explorer 身份，枚举其 Progman/WorkerW 图标父层。复核直接父子关系，使用 WS_CHILD、透明 layered 和 toolwindow 样式，仅操作自己的窗口。Progman 自绘壁纸或其明确 WorkerW 壁纸子层均需保持图标高于宿主。Explorer 销毁父窗时安全结束本次生命周期。
## Risks / Trade-offs
未知或歧义拓扑退出；检查本机实测窗口句柄、Shell 层级并记录系统版本。24H2+ 需另有该版本实机证据。
