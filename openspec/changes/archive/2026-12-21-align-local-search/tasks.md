## 1. 轻量快捷搜索与本地最近列表

- [x] 1.1 按图 35、36、42、43 核对搜索范围、空态、失焦关闭及热键冲突。
- [x] 1.2 验证无 Everything、禁用、超时、同步重建、关窗释放和重复打开。
- [x] 1.3 运行 dotnet build -c Release、win-x64 Native AOT 发布及适用冒烟，记录输出和未覆盖项。

## 完成记录

- 独立工作树从 cb2320f 构建。dotnet build -c Release 0 警告 0 错误。python -B scripts/package-portable.py --output publish/search.zip 退出 0，win-x64 Native AOT ZIP SHA256 7783b1d03e39609e501f838b7ea59e089a126c1b93b5ef68c3b69db43fe90c82。
- 22621 来宾，禁网禁剪贴板，run-search.ps1 执行六组检查，均退出 0，见 [原始结果](search-results.txt)。Windows 确认 Alt+X 所有权，冲突保留旧键、改键重启、失焦和 Esc 关闭、连续同步与回收旧工作进程通过。输入 MSAA 名称为“搜索桌匣与文件”。无 Everything、关闭提供程序和无响应均可本地检索。
- 对照 35、36：[空态](empty.png) 640×48，放大镜加框内提示，结果固定顶边向下展开。[最近文档](recent.png) 2 行为 640×128，使用本地可访问记录，保留路径。图 42、43 仅作桌面入口参照，不引入账号卡片。桌面右键路由、格内目录范围由关联案集成，跨屏真机及 24H2 未覆盖。
