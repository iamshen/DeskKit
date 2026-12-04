## 1. 格子创建、映射和导航

- [x] 1.1 扩展布局和系统目录选择，接通托盘的普通格子与映射命令。实测新建和目录确认分别保存格子，取消选择保持布局。
- [x] 1.2 双击目录、打开文件、返回、实时刷新以及仅移除布局的取消映射均通过原生预览实测。
- [x] 1.3 临时目录与原生预览冒烟、构建、19 项测试、Native AOT 和 OpenSpec 校验全部通过。

## 完成记录

2026-12-04，Windows 11 企业版 x64，内部版本 22631，.NET SDK 11.0.100，基线 `6f89852`。

- `dotnet build`：0 个警告、0 个错误，退出 0。`dotnet test --no-build`：Core 18 项、Engine 1 项通过，退出 0。
- `dotnet publish src/DeskKit.App -c Release -r win-x64`：`Generating native code`，退出 0，`DeskKit.exe` 4100608 字节。
- `powershell.exe -NoProfile -File tests/smoke/fence-mapping.ps1`：`ordinary_and_mapped_saved=True; cancelled_picker_preserved_layout=True`、`entered_directory=True; watched_file_opened=True; returned_to_root=True`、`unmap_removed_only_layout=True; source_files_preserved=True`、`preview_exit=0`。
- `./tests/smoke/fence-render.ps1`：明、暗、全透明、不透明列表四项独立原生预览都退出 0，这四轮报告 `hardware=True`。
- 预览使用明确传入的临时布局和临时源目录。未启动 Explorer 桌面宿主，也未使用真实用户或公共桌面作为测试样本。
