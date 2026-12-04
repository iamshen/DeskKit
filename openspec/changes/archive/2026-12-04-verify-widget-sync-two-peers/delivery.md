# 交付
提交信息：test(widgets): 验证 Syncthing 双端同步和断线恢复

## 验收

### 环境与数据边界

`5ae3197`，Windows 主机 22631 与 Windows Sandbox 来宾，.NET SDK 11.0.100。`scripts/package-portable.py` 真实发布 win-x64 Native AOT App 与 CLI，便携包 SHA-256 `9599a9338d74d03e95d2a44bd6c7f641bb7b2fa1e3c7e83ba43f6c2d269d1874`。使用 Syncthing v2.1.7 Windows amd64。GitHub Release API 记录的官方 ZIP 摘要与本地文件一致，均为 `3ce7da770f546a8d02b65b2e7ee31f2a3b8b7c3f990ede045590cca4172ecfe1`。[官方发行版](https://github.com/syncthing/syncthing/releases/tag/v2.1.7)

两端生成不同的 Syncthing 证书、进程、配置和本地同步根。禁用全局/本地发现、公共中继、自动端口映射、升级和报告。两端通过沙盒虚拟网络和仅绑定主机 loopback 的测试转发连接，转发原样传递两端设备身份认证后的 TLS 字节。沙盒临时入站规则只允许虚拟网关访问本次程序和 TCP 端口。映射控制目录只传递阶段指令与校验摘要。实际快照经 Syncthing 在各自本地同步根写入。两端均从常规便携入口启动，使用空布局和独立合成数据。此次验证覆盖主机与同机虚拟来宾两个设备身份。

### 实际流程

主机从真实设置发布带便签、待办、日程和 PNG 原图的版本，来宾在运行中的原生控件读回数据。来宾随后编辑并发布，主机运行中的窗口自动应用。测试关闭专用 TCP 路径的在途套接字和后续连接请求，两端程序保持运行。主机此时发布第三份快照，来宾的文件、待办和便签保持旧值。重新启用同一个 TCP 路径，验证 Syncthing 自动重连、第三个文件原始字节一致，以及来宾原进程自动显示便签、待办和日程。三份不可变 ZIP 均核对跨端 SHA-256，原图字节核对一致。

| 实测轮次 | TCP 路径中断 | 重新开通至自动入站 | 两端进程与数据 |
| --- | ---: | ---: | --- |
| 1 | 6.97 秒 | 5.16 秒 | 同一对正常宿主运行，双向文件和图片一致，断线快照未提前抵达 |
| 2 | 7.37 秒 | 5.05 秒 | 同一对正常宿主与同步进程运行，断线期间来宾便签正文逐字不变，重连后自动更新 |

原始 [第一轮 JSON](evidence-first.json) 和 [最终夹具 JSON](evidence-final.json) 保存三个版本的包名、跨端哈希、TCP 角色、原图哈希、运行中进程及计时。这两轮分别以 `tcp-client` 和 `tcp-server` 报告已认证的连接。最终轮主机 Python 退出 0，来宾状态 `PASS`，两端测试提供程序停止，沙盒关机并关闭本次客户端。

### 复现

将实际便携发布包 `DeskKit-portable.zip`、已校验的 `syncthing.exe` 和 Python x64 运行时放在输入目录。将 `tests/smoke` 的 `widget-sync-two-peers.py`、`calendar_window.py`、`settings_window.py`、`portable_fixture.py` 放在输入目录的 `tests` 中，Python 可执行文件放在 `python\python.exe`。把 `run-widget-sync-peer-sandbox.ps1` 放在输入根。启动联网 Windows Sandbox，将输入目录只读映射至 `C:\fixture`，空控制目录可写映射至 `C:\control`，关闭剪贴板重定向。登录命令为 `powershell -NoProfile -ExecutionPolicy Bypass -File C:\fixture\run-widget-sync-peer-sandbox.ps1`。主机同时从仓库用 Python 运行 `tests/smoke/widget-sync-two-peers.py host --provider <syncthing.exe> --bundle <DeskKit-portable.zip> --workspace <新的本地目录> --control <同一控制目录>`。主机输出结果 JSON，来宾输出结果状态后退出。Syncthing API、直连和共享参数见[官方配置文档](https://docs.syncthing.net/users/config.html)与[连接 API 文档](https://docs.syncthing.net/rest/system-connections-get.html)。
