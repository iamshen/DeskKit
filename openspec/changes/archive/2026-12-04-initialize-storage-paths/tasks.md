## 1. 初始化存储目录

- [x] 1.1 实现 Core 路径初始化与 App 启动失败处理，验证常规、便携及不可写路径。路径专项用例 6 项通过，真实 ACL 拒绝时显示错误窗口。
- [x] 1.2 验证 .NET 11 构建、解决方案测试、win-x64 Native AOT 发布及真实入口便携冒烟。构建、测试和发布均退出 0，便携原生进程退出 0。

## 完成记录

2026-12-04，Windows 11 企业版 x64，内部版本 22631，SDK 11.0.100。

- `openspec validate 2026-12-04-initialize-storage-paths --strict`：有效，退出 0。
- `dotnet build`：0 个警告、0 个错误，退出 0。
- `dotnet test tests/DeskKit.Core.Tests --no-build --filter FullyQualifiedName~PathResolverTests`：6 通过，0 失败，退出 0。
- `dotnet test --no-build`：Core 7 通过，Engine 1 通过，0 失败，退出 0。
- `dotnet publish src/DeskKit.App -c Release -r win-x64`：`Generating native code`，退出 0；`DeskKit.exe` 为 1210880 字节。
- 在独立临时目录将发布产物与 `portable.flag` 放入 `program`，用 `Start-Process -WorkingDirectory <working> -Wait -PassThru` 启动：退出 0；仅在 EXE 旁创建 `data` 和 `cache`，二者未留探测文件，`working` 保持空目录。
- 在已存在的便携 `cache` 上执行 `icacls <cache> /deny '*S-1-1-0:(WD)'`，从同一独立工作目录启动原生产物。实测显示标题 `DeskKit 无法启动`，关闭后退出 1。ACL 已撤销。
