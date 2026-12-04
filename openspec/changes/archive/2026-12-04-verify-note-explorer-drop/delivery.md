提交消息：test(notes): 验证 Explorer 真实拖入和便签恢复

## 复现

从 `c4c4e2e` 使用 SDK 11.0.100 执行 `dotnet publish src/DeskKit.App -c Release -r win-x64`，退出 0。原生 DeskKit.exe 为 7,299,584 B，SHA-256 为 `4736008a830306e79de75cec9c3e41a277bdb6f32e7a48f20277c68e73d5994b`。

Windows Sandbox 禁用网络和剪贴板重定向。映射同次发布的 DeskKit.exe、DeskKit.Guard.exe、e_sqlite3.dll 到只读 `C:\fixture`，将本夹具与 calendar_window.py、portable_fixture.py 放在其 `tests\smoke` 子目录。用隔离来宾的 Python 执行 `python -X utf8 -B C:\fixture\tests\smoke\note-explorer-drop-sandbox.py --app C:\fixture\DeskKit.exe --output C:\results\result.json`。程序复制到来宾临时目录，以零格子布局从无参数正常入口启动，在来宾 Explorer 中创建临时文件行。送达便签和 Win+D 使用真实 SendInput。

Windows 11 22621.3296 单屏的整组命令退出 0。源 PNG 的 SHA-256 为 `217828a8b27e456bd363ca5e7d25c8ebd7e6524a55ed3963a0c3364421bd0f52`，拖入和重启后均比对附件原字节，并从便签原生窗口读回预览像素。来宾随后正常关机。
