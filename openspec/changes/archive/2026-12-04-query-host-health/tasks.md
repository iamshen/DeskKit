## 1. 桌面宿主健康查询

- [x] 1.1 在现有 App 管道接入健康查询，由 Host 实时检查 HWND 和层级。在 Cli 中解析 JSON 并以 0、2、3 报告结果。
- [x] 1.2 在 AOT 发布包上从真实 CLI 复验健康、离线、异常、协议错误和应答超时，核对唤醒仍可用。

## 完成记录

2026-12-04，Windows 11 企业版 10.0.22631、会话 2、.NET SDK 11.0.100，复验基线 `03e3097`。

- `openspec validate 2026-12-04-query-host-health --strict`：退出 0。
- 归档后 `openspec validate --all --strict`：退出 0，8 项通过。
- `dotnet build`：退出 0，0 警告、0 错误。`dotnet test`：退出 0，8 项通过。
- `dotnet publish src/DeskKit.App -c Release -r win-x64` 和 `dotnet publish src/DeskKit.Cli -c Release -r win-x64`：均退出 0，均输出 `Generating native code`。App 2,927,616 字节，CLI 2,866,688 字节。
- `./tests/smoke/ping.ps1`：退出 0。真实窗口报告 `{"version":1,"hwnd":"0x90CE6","parentClass":"Progman","isWindow":true,"bottomLayer":true}`，并通过 Win32 复核 HWND 对应启动的宿主 PID 22404。重复启动回执退出 0，正常关闭后退出 2。管道夹具验证健康 0、错误层级 3、失效窗口 3、无效 JSON 3、漏字段 3、应答超时 2。
- `./tests/smoke/single-instance.ps1`：退出 0。管道 ACL 只允许当前用户 SID，无效请求被拒绝，强制终止后新宿主 PID 25736 重新取得锁，重复启动 PID 9744 获得回执并退出 0。

真实桌面验证使用 22631。Win11 24H2+ 和第二个 Windows 登录会话需要对应环境复验。
