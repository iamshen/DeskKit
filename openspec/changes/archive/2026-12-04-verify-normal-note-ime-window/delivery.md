提交消息：fix(notes): 以普通顶层编辑时段保留便签拼音提交

## 真安装对照

Windows Sandbox 22621.3296 单屏、SDK 11.0.100 与 WiX 4.0.6。App 和 CLI 都按 win-x64 Native AOT 发布后构建 MSI 1.0.3。安装退出 0。MSI 5,361,664 B，SHA-256 `26f55f97cf2fbbc9db9ac306497d6483bbab058f54fb77ac81783b0069f93c5a`，来宾 EXE SHA-256 `df8dc08b847d39802d9e8448942fbefdd2812a43bf890e040fb305865d07792d`。

以禁网和禁用宿主剪贴板重定向的来宾配置安装，设置 en-US 和 zh-CN 微软拼音 TIP。执行 `python -X utf8 -B tests/smoke/installed-note-ime-window-sandbox.py --require-interaction --output <JSON>`。脚本使用真实安装目录，并以无参数启动，右侧 Explorer 由物理点击取前台焦点。相同便签 HWND 与正文 EDIT 先完成真实置顶正对照，再以普通顶层提交一次“你好”。临时阶段原生置顶位及 SQLite 偏好为 0。输入法用扫描码输入 nihao，空格后读回实际提交，未通过 Unicode 注入该段文本。

便签、正文保持同一位置。主便签的原生选区 [0,11]，Ctrl+V 纯文本及 Ctrl+Z 后恢复“恢复与搜索测量你好你好”。图片实际粘贴后生成 BMP，预览 RGB 为 (17,183,92)，Tab 将焦点移至图片按钮。两次 Win+D 后同一 EDIT 随原便签回到桌面层，外部 Explorer 取焦也恢复嵌入。主、第二便签的置顶偏好在退出前均为 0。重启后两张便签原几何分别恢复为 (92,123,412,363) 和 (64,445,384,685)，保留正文和图片。两次正常退出均恢复真实图标列表和原生偏好。[完整原始记录](installed-interaction-22621.json)

初版只按即时失焦事件恢复时，首次 Win+D 已观察到 WorkerW 前台，便签仍为可见普通顶层。最终候选用仅在编辑期间存在的本窗口定时器覆盖该顺序；实际 Win+D 双向通过。

## ce004e1 重放复验

将此变更重放至 `ce004e1`，产品代码提交 `62f38da`。App 与 CLI 的 win-x64 Native AOT 和 WiX 构建重新通过，MSI SHA-256 为 `0a7b2ad377cdc8196a8bf16b888551176e855537475a0702d3db5999051fdf12`，来宾 EXE SHA-256 为 `2a063afed3e7f00ca1e3e03f9e54de673bedae36ff21aa63bf8eb325037b871e`。同口径 Sandbox 真安装和全组交互均退出 0，置顶正对照及普通顶层均提交实际拼音；两便签偏好保持 0，Win+D 和原位置恢复，重启后的图片像素一致。[重放后的原始记录](installed-interaction-ce004e1.json)
