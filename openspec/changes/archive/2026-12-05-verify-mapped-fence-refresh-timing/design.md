## Context

挂载测量已有通过 UpdateLayeredWindow 后记录的 QPC。现有像素轮询可能先提交多次阻塞的 PrintWindow，再读到内容变化。

## Decisions

- 安全挂载使用相同映射格真实 HWND、完全匹配的名称与 Shell 位图、清空像素以及退出恢复验证。
- 先区分文件操作、窗口提交、GDI 读回和 Python 像素裁剪。后续按对照结果确定是否调整测量触发点或产品路径。
- 保持 100 ms 文件批次、200 ms 像素上界、原生 OLE 和受保护的真实桌面。
