# 工程交接

- AOT 宿主健康协议采用 `JsonSerializerContext` 和必填构造参数校验，漏字段应归为协议异常。运行 `tests/smoke/ping.ps1` 同时核对真实窗口 PID、各退出码和共享管道的唤醒回执。

- Windows 上命名管道的 `CurrentUserOnly` 使用令牌 Owner SID。需要按账户隔离时，管道 Owner 和 DACL 显式使用 `WindowsIdentity.User`，并核实对端实际会话 ID。发布后运行 `tests/smoke/single-instance.ps1` 核对真实 DACL、重复启动回执和强杀后的锁释放。

- Stage 0 已验收。磁盘有 cl.exe 仍可能缺少已注册的 MSVC x64/x86 组件；用 vswhere 查询组件，使用 VS Installer 补全桌面 C++ 工作负载与 Windows SDK。复验 SDK 11.0.100 构建、测试、win-x64 AOT 发布和进程启动均成功，空壳 DeskKit.exe 为 1057792 字节。
- 常规与便携路径在主程序启动时初始化。目录存在仍可能因 ACL 无法写入；探测文件使用独占创建和关闭时删除，在 Windows 临时目录对缓存目录用 `icacls /deny '*S-1-1-0:(WD)'` 复验，原生程序提示后退出 1。当前验收机内部版本 22631，M1 的 24H2+ 交互须在符合版本的系统上复验。
- PRD §9.3 的 notes DDL 混入 ℹ。归档保持原字节；可执行定义使用 openspec/specs/data-schemas.md，已通过 Python json.loads 和 SQLite 内存库 executescript（含 FTS5）验证。
- Win11 22631 上，只有 PerMonitorV2 清单时，WS_EX_LAYERED 子窗口创建失败且 GetLastError 为 0。向清单加入 Windows 10/11 supportedOS 后重新 AOT 发布，mount.ps1 已从真实 EXE 读回 Progman 父层、正确 Z 序并正常关闭。

- Windows PowerShell 5.1 无 BOM 时可能用系统代码页解析 UTF-8 源码。含中文对话框标题、产品名或版本资源的 smoke 脚本保留 UTF-8 BOM，使用 powershell.exe -NoProfile -File tests/smoke/conflicts.ps1 复验真实标题与产品名。
