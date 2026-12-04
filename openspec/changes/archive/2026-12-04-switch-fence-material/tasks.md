## 1. 实现与验收

- [x] 1.1 材质持久化、应用与兼容回退。
- [x] 1.2 Windows 原生画面取证与透明度端点复验。
- [x] 1.3 Native AOT、回归及归档。

## 实测

- Windows 11 22631 同进程探针，Desktop Acrylic 的 DWM 属性在顶层 HWND 返回 0，在普通与 WS_EX_LAYERED 子 HWND 均返回 0x80070006。屏幕 DC 无法读取像素，使用 DeskKit.exe 传给 UpdateLayeredWindow 的原生缓冲和独立窗口 PrintWindow 读回。
- .NET SDK 11.0.100，以 6e8009c 为基线发布 win-x64 Native AOT 退出 0，DeskKit.exe 为 7,049,216 字节。
- `python -X utf8 -B tests/smoke/fence-material.py --verify-system-wallpaper --evidence <新证据目录>` 退出 0。同一测试底图的硬边在亚克力模式下沿横线得到红通道 148、119、83、48、21，纯色在整块区域保持相同颜色及 45% Alpha。圆角保留，0% 与 100% 端点、不可用壁纸的纯色回退、原生设置取消与立即更新、重启及切回纯色均通过。
- 当前 Windows 壁纸通过只读 COM 读取、WIC 解码并完成同一合成路径。仅核对覆有实际背景的像素 Alpha，证据文件只包含合成测试底图和它的原生格子输出。实机未覆盖跨屏拖动或 Win11 24H2。
- `fence-render.ps1` 的浅色、深色、透明、全不透明列表与图标测试均通过，硬件 D2D 实测为 True。五页原生导航、外观字体和字号、圆角、配色、单格及全局不透明度回归通过，Core 46 项通过。
