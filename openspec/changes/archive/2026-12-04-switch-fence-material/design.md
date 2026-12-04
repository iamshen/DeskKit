## Context

现有格子是通过 UpdateLayeredWindow 合成的 Explorer 子窗口。Windows 11 22631 的同进程探针中，Desktop Acrylic 背景属性在顶层窗口返回成功，在普通和分层子窗口均返回 0x80070006。DwmExtendFrame 对两类子窗口返回 0x80070057。Windows 文档也指出旧版 DwmEnableBlurBehindWindow 从 Windows 8 起不再产生模糊。[DWM 模糊 API](https://learn.microsoft.com/windows/win32/api/dwmapi/nf-dwmapi-dwmenableblurbehindwindow)

## Decisions

- 保留分层子窗，通过只读系统壁纸接口获取背景，按显示位置和 DPI 取样并模糊后用 Direct2D 绘制。格子在图标下方，底层来源是壁纸或桌面背景色。
- 现有皮肤值继续决定染色与透明端点。壁纸无法读取时沿用半透明纯色，避免黑块或覆盖原生图标。
- 隔离预览可向同一渲染路径提供已知壁纸并导出原生输出像素，实际色差和边缘扩散可重复验证。
