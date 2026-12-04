# 工程交接

- Stage 0 已验收。磁盘有 cl.exe 仍可能缺少已注册的 MSVC x64/x86 组件；用 vswhere 查询组件，使用 VS Installer 补全桌面 C++ 工作负载与 Windows SDK。复验 SDK 11.0.100 构建、测试、win-x64 AOT 发布和进程启动均成功，空壳 DeskKit.exe 为 1057792 字节。
- 常规与便携路径在主程序启动时初始化。目录存在仍可能因 ACL 无法写入；探测文件使用独占创建和关闭时删除，在 Windows 临时目录对缓存目录用 `icacls /deny '*S-1-1-0:(WD)'` 复验，原生程序提示后退出 1。当前验收机内部版本 22631，M1 的 24H2+ 交互须在符合版本的系统上复验。
- PRD §9.3 的 notes DDL 混入 ℹ。归档保持原字节；可执行定义使用 openspec/specs/data-schemas.md，已通过 Python json.loads 和 SQLite 内存库 executescript（含 FTS5）验证。
