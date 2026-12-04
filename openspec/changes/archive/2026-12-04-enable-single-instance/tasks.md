## 1. 单实例与唤醒

- [x] 1.1 在 App 启动入口接入全局锁和按账户、会话限制的管道。运行 `dotnet build` 和 `dotnet test`。
- [x] 1.2 从 win-x64 AOT 发布包运行 `tests/smoke/single-instance.ps1`，验证重复启动确认、拒绝无效数据、锁被占用时的退出状态及强制停止后的重新启动。

## 完成记录

2026-12-04，Windows 11 企业版 10.0.22631、会话 2、.NET SDK 11.0.100，基于 `522ac3f`。

- `openspec validate 2026-12-04-enable-single-instance --strict`：退出 0。
- 归档后 `openspec validate --all --strict`：退出 0，5 项通过。
- `dotnet build`：退出 0，0 警告、0 错误。
- `dotnet test`：退出 0，Core 7 项、Engine 1 项均通过。
- `dotnet publish src/DeskKit.App -c Release -r win-x64`：退出 0，输出 `Generating native code`，`DeskKit.exe` 2,415,616 字节。
- `./tests/smoke/single-instance.ps1`：连续 2 次退出 0，首次输出如下。

~~~text
NO_ENDPOINT secondary=8660 exit=2
PIPE_ACL only current user SID is allowed
INVALID_REQUEST rejected
ACTIVATE primary=4652 secondary=17912 session=2 exit=0
RESTART primary=29772 secondary=32252 session=2 exit=0
~~~

测试机仅有一个已登录会话。跨账户权限核对到真实管道的 Owner 和 DACL，异会话校验由管道两端的 Windows API 执行。第二个真实 Windows 登录会话和 Win11 24H2+ 仍待复验。在首个登录会话保留桌匣主实例，从第二个账户或同账户另一会话启动相同可执行文件，应退出 2 且原实例继续运行。
