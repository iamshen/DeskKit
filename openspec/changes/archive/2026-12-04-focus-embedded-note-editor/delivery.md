提交消息：fix(notes): 点击嵌入便签正文时交接编辑焦点

## 焦点与输入验收

从 `3c15623` 的产品源码和本案焦点改动以 .NET SDK 11.0.100 与 WiX 4.0.6 构建 App、CLI 和 MSI 1.0.3。 `python -X utf8 -B scripts/package-installer.py --version 1.0.3 --wix <wix.exe> --output <候选 MSI>` 退出 0，MSI 为 5,361,664 B，SHA-256 为 `1a7d0f49e6fb815f988ba4c230015638adee351ba91d09c422b2577344e392cb`。Windows Sandbox 22621.3296 来宾内 `msiexec /i /qn /norestart` 退出 0，已安装 DeskKit.exe SHA-256 为 `a8f3d0ff47dfe80f5263e8d253aba0aaeee908feb0f782c42248233b564b6c2e`。

禁用网络和剪贴板映射。真实安装后执行 `python -X utf8 -B tests/smoke/installed-note-focus-sandbox.py --standalone --require-interaction --output <JSON>`，脚本从安装目录无参数启动。SendInput 先后点击两张嵌入便签的真实 EDIT，交替键入 ASCII 与 Unicode 中文。Explorer 文件夹通过物理点击重新取得前台焦点，随后点击原便签恢复其编辑器焦点。对同一 HWND 做嵌入、置顶、切回嵌入，每次以物理点击与键入验证。实际 Win+D 两次分别露出便签、恢复 Explorer 遮挡。正常退出和重启后继续编辑，第二次关窗后 SQLite 分别读回“恢复与搜索测量q文zm再”和“另一张原生便签中”，图标恢复双读通过。[焦点通过的完整记录](focus-pass-22621.json)

## 微软拼音组合提交另行定位

同一隔离来宾为临时账户添加微软拼音 TIP，启用 `--require-pinyin` 并输入 nihao。嵌入 EDIT 收到 WM_IME_SETCONTEXT、WM_IME_STARTCOMPOSITION 及逐个 WM_IME_COMPOSITION，焦点持续在 EDIT。空格和数字 1 之后仍无 GCS_RESULTSTR。切到独立置顶时，同一 EDIT 收到 GCS_RESULTSTR 与 WM_IME_CHAR，实际提交“你好”。给嵌入 EDIT 恢复 IACE_DEFAULT 的对照仍无法完成提交，该试验不进入产品。[原始输入对照](pinyin-comparison-22621.json)与[原始消息](pinyin-messages-22621.txt)。[Microsoft 拼音输入配置](https://learn.microsoft.com/en-us/windows-hardware/manufacture/desktop/windows-language-pack-default-values?view=windows-11)
