- [x] 1.1 接入托盘、原生待办添加勾选和恢复，验证可访问名称、键盘输入、持久化与发布包。

## 验收证据

- Windows 11 企业版内部版本 22631、win-x64、.NET SDK 11.0.100。`dotnet build DeskKit.slnx --nologo` 退出 0，0 警告、0 错误；`dotnet test DeskKit.slnx --no-build --nologo` 退出 0，共 41 项通过。
- `dotnet publish src/DeskKit.App -c Release -r win-x64` 与 `dotnet publish src/DeskKit.Cli -c Release -r win-x64` 均生成 Native AOT 程序并退出 0。`DeskKit.exe` 为 5,161,984 字节，`deskkit-cli.exe` 为 4,941,312 字节。
- `powershell -NoProfile -ExecutionPolicy Bypass -File tests/smoke/todo-panel.ps1` 退出 0。在隔离数据目录从实际 EXE 的托盘命令打开原生面板，MSAA 验证编辑框、列表和任务名称，原生窗口消息验证 Enter、点击、Space、完成项沉底、关闭销毁、同进程重开及进程重启读回。窗口像素显示未完成项和已完成项分别有 0、133 个绿色像素，完成项最大文字红通道对比度为原文字的 0.671，字形间隙检测到 28 个删除线像素；绘制参数为 55% 文字不透明度。
- `python tests/smoke/todo-storage.py` 退出 0。运行 Native AOT CLI 验证新增、列举、原 JSON 字段、完成、重复完成、恢复、其他数据和临时数据库释放。
