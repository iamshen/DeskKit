## 1. 持久化桌面格子布局

- [x] 1.1 实现布局回退、夹紧和非破坏性写入，运行 Core 布局回归用例。
- [x] 1.2 使用发布版 Native AOT CLI 在隔离便携目录验证读写、未知字段保留与损坏文件拒绝写入。

## 完成记录

2026-12-04，Windows 11 企业版 22631，.NET SDK 11.0.100，复验基线 `c9d92d1`。

- `openspec validate 2026-12-04-persist-fence-layout --strict` 退出 0。
- 归档后 `openspec validate --all --strict` 退出 0，13 项通过。
- `dotnet build` 退出 0，0 警告、0 错误。`dotnet test` 退出 0，17 项通过，含 9 项布局测试。覆盖同设备最接近快照、夹紧、副屏离线及重连、保存新分辨率、并发写入和外部改动拒绝。
- `dotnet publish src/DeskKit.Cli -c Release -r win-x64` 与 `dotnet publish src/DeskKit.App -c Release -r win-x64` 均退出 0，输出 `Generating native code`。CLI 3,759,104 字节，App 3,377,152 字节。
- `./tests/smoke/layout.ps1` 退出 0，运行于测试脚本创建的临时便携目录。

~~~text
CHECK_LAYOUT exit=0 snapshots=2
SET_FENCE_BOUNDS exit=0 saved=docs x=-40 y=32.5 preserved=unknown-fields-and-other-resolution
CORRUPT_LAYOUT exit=2 preserved=original-bytes
~~~

- `./tests/smoke/directory-catalog.ps1` 退出 0。列表、Unicode/属性、两个目录的防抖通知、重命名和删除回归通过。

显示器解析使用 Core 测试输入覆盖。格子渲染接入与物理副屏拔插属于后续子案验收。
