## 1. 原生桌面格子

- [x] 1.1 原生格子窗口、Direct2D / DirectWrite、Shell 文件图标、色板、透明度和窗口 DPI。
- [x] 1.2 从 DeskKit 正常入口装配格子、双目录快照、持久布局及目录刷新。隔离窗口验证相同装配类。
- [x] 1.3 严格规格校验、构建、测试、AOT 发布及独立窗口冒烟。

## 完成记录（2026-12-04）

- 基线 d730fe5，Windows 11 企业版 10.0.22631，当前屏实测 96 DPI，SDK 11.0.100。
- openspec validate 2026-12-04-render-desktop-fence --strict 退出 0。dotnet build 退出 0，0 警告、0 错误。dotnet test --no-build 退出 0，Core 16 项、Engine 1 项。
- dotnet publish src/DeskKit.App -c Release -r win-x64 退出 0；Generating native code，DeskKit.exe 3,944,448 字节。
- powershell.exe -NoProfile -File tests/smoke/fence-render.ps1 -RequireHardware 退出 0。用新建文件和文件夹、真实原生独立窗口及合成用像素缓冲确认图标、文字、主题、透明圆角、标题/正文透明度和窗口宽高。

~~~text
light dpi=96 pixels=392 x 312 hwnd=12454650 hardware=True folderPixels=432 textPixels=88 exit=0
dark dpi=96 pixels=392 x 312 hwnd=11799376 hardware=True folderPixels=430 textPixels=77 exit=0
transparent dpi=96 pixels=392 x 312 hwnd=12585722 hardware=True folderPixels=430 textPixels=79 exit=0
opaque-list dpi=96 pixels=392 x 312 hwnd=11930448 hardware=True folderPixels=430 textPixels=67 exit=0
~~~

- 使用临时双目录和独立窗口通过托管测试入口调用正式装配类。两个目录下同名文件均保留，监听后新增文件令已呈现的条目从 2 变为 3。托管测试入口使用反射，编译器对该临时探针报裁剪警告；正式产品构建与 AOT 发布没有相关警告。

~~~text
same-name retained=2
fence=12782330 hardware=True
watcher updated live window from 2 to 3 items
~~~

- 空目录 AOT 独立预览在启动 2 秒后实测工作集 28,323,840 B，Private Bytes 13,410,304 B。M2 的产品内存目标待后续实测与优化。

当前覆盖为独立窗口读回和 100% 实际 DPI。真桌面挂载及图标接管组合、150% 高 DPI、跨屏迁移和 Win11 24H2+ 仍待对应实机环境复验。
