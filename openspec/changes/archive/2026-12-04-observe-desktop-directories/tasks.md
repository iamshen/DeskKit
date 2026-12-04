## 1. 桌面和映射目录 IO

- [x] 1.1 实现稳定数据类型、目录枚举以及变更合并。原生 CLI 使用 Shell 接口输出初始快照和更新。
- [x] 1.2 在 Windows 临时目录验证一级内容、并行根监听、重命名与删除、合并延迟和错误退出。连续三轮首批更新为 156、158、152 ms。
- [x] 1.3 验证构建、解决方案测试、App 与 CLI 的 win-x64 Native AOT 发布和 OpenSpec 严格校验。

## 完成记录

2026-12-04，Windows 11 企业版 x64，内部版本 22631，.NET SDK 11.0.100。起始提交 `779f931`。

- `dotnet build`：0 个警告、0 个错误，退出 0。`dotnet test --no-build`：Core 7 项、Engine 1 项通过，退出 0。
- `dotnet publish src/DeskKit.Cli -c Release -r win-x64` 和 `dotnet publish src/DeskKit.App -c Release -r win-x64` 均生成原生代码并退出 0。CLI 3421696 字节，App 3377152 字节。
- `./tests/smoke/directory-catalog.ps1` 连续三次退出 0。实测一级枚举包含 Unicode 名称、隐藏属性和绝对路径。两个目录的突发变更各只产生一条快照，重命名和删除只更新受影响根。缺根退出 2。
- 所有文件写入和读取样本都在临时目录。用户和公共桌面的实际内容与变化不作为本轮冒烟样本。
