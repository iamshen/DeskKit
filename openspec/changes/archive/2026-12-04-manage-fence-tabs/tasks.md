## 1. 格子标签页

- [x] 1.1 实现活动标签、合并和拖出操作，验证布局兼容与保留原数据。
- [x] 1.2 在原生格子会话接通标题拖动、标签切换及拖出，发布 AOT 并在独立临时布局实测完全流程。

## 完成记录

基线 `eedbf9f` 执行 `dotnet test tests/DeskKit.Core.Tests --filter FullyQualifiedName~FenceTabsTests`，退出 0，4 项通过。覆盖重载后的标签内容、重复标签 ID、工作区夹紧、锁定和无效操作、取消活动映射、跨屏创建快照和来源扩展字段。

2026-12-04，在 Windows 11 22631 / 主屏 96 DPI / .NET SDK 11.0.100 上基于 `ca25612` 复验。

- `openspec validate 2026-12-04-manage-fence-tabs --strict` 退出 0。
- 归档后 `openspec validate --all --strict` 退出 0，19 项通过。
- `dotnet build` 退出 0，0 警告、0 错误。`dotnet test` 退出 0，30 项通过。
- `dotnet publish src/DeskKit.App -c Release -r win-x64` 退出 0，App 4,175,872 字节。
- `./tests/smoke/fence-tabs.ps1` 退出 0，向运行于临时数据目录的 `--preview-fences` 窗口发送原生鼠标消息并验证保存文件、原生窗口标题和 HWND 数量。

~~~text
MERGE native=1 source-paths=2
SWITCH active=left-files restart=verified
CANCEL layout=unchanged
DETACH native=2 origin=left original-files=preserved
~~~

- `./tests/smoke/fence-render.ps1` 退出 0，浅色、深色、透明和不透明列表 4 组画面回归通过。
- `./tests/smoke/fence-position.ps1` 退出 0，移动、八向缩放、取消回滚、锁定和重启后恢复通过。

Windows 实机使用独立预览，没有接管桌面图标。跨屏快照行为由 Core 测试覆盖，跨屏拖出和不同 DPI 组合尚无实机证据。
