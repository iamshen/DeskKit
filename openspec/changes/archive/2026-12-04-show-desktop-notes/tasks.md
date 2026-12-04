# 任务

- [x] 1.1 实现托盘新建、多便签编辑与位置恢复、可访问编辑控件和图片粘贴及展示；通过构建、测试、AOT 和原生隔离冒烟。

## 验收证据

- Windows 11 企业版 22631，活动显示器 `\\.\DISPLAY113`，.NET SDK 11.0.100。`dotnet build DeskKit.slnx --nologo` 退出 0，0 警告、0 错误。`dotnet test DeskKit.slnx --no-build --nologo` 退出 0，共 41 项通过。
- `dotnet publish src/DeskKit.App -c Release -r win-x64` 与 `dotnet publish src/DeskKit.Cli -c Release -r win-x64` 退出 0，生成 Native AOT；基于 `d75eb3b` 的主程序 `DeskKit.exe` 为 5,448,192 字节。
- 原生 `tests/smoke/note-windows.ps1` 退出 0。由托盘命令 9 新建两个独立窗口，MSAA 读回“便签正文”与图片按钮名称，复验中文、多行、关闭前编辑冲刷、窗口销毁和进程重启。两个窗口恢复到 `(54, 62, 366, 288)` 和 `(380, 95, 329, 216)`。
- 同一测试向真实编辑框发送 `WM_PASTE`，由隔离临时文件提供 2048×1024 PNG 与打包 DIB 字节。PNG 及加 BMP 文件头后的 DIB 与来源文件 SHA-256 相同。`PrintWindow` 捕获便签缩略图、放大视图、重启后 PNG 和 DIB 图像，中心像素均为 `(104, 46, 209)`。`python tests/smoke/note-storage.py` 原有存储回归通过，日历和待办的真实预览回归通过。
- Windows 窗口站创建返回访问拒绝（5），系统剪贴板入口及真实 Ctrl+V 组合键留待实机验证。用户剪贴板保持原样。本轮为单显示器环境，尚未实测副屏固定或跨 DPI 拖动。
