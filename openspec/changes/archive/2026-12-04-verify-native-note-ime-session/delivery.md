提交消息：test(notes): 对照临时原生 EDIT 顶层的拼音提交

Windows Sandbox 22621.3296，SDK 11.0.100 与 WiX 4.0.6，win-x64 Native AOT 安装退出 0。诊断 MSI SHA-256 为 `0f199e7ebf61c123c11c1185babd83b7c756a0d73700b1f217143ba04dd4d078`，EXE SHA-256 为 `2f16007a44e482ced7e2c86b504dd976532464a44edd512e3533386e20ca9ec9`。

从 `99189d8` 应用[原型补丁](native-editor-window-experiment.patch)并构建 MSI，在已配置微软拼音 TIP 的隔离来宾真实安装。执行 `python -X utf8 -B tests/smoke/installed-note-ime-session-sandbox.py --output <JSON>`。脚本用无参数安装入口启动。真实点击后，记录了临时顶层等于 EDIT 的根窗口及前台窗口，并与 Explorer 进程隔离。正文保持既有 HWND、矩形 (96,151,384,304) 和 MSAA 名称“便签正文”，便签根窗口继续嵌入。选区 [0,7] 后键入，再 Ctrl+Z 恢复原始正文。

微软拼音开启时键入 nihao，空格和数字 1 后均未提交中文。Shift 切为英文后可编辑同一 EDIT。取得进程自有前台顶层不足以在只移动现有 EDIT 的模式下获得拼音提交；其具体原因仍待区分，保留该原型为诊断补丁。[原始来宾记录](native-editor-window-22621.json)
