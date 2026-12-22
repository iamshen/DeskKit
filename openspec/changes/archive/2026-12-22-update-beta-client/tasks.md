# 验收
- [x] 1.1 筛选更高公测版，拒绝损坏下载，保留用户数据并支持退出后换包。

- Windows x64，dotnet build -c Release -p:DeskKitBeta=true 0 警告 0 错误，dotnet test -c Release 72 通过。release.ps1 分别构建 v1.0.22-beta.1 和 beta.2，AOT、WiX 均返回 0。
- 断网 Windows 沙盒内使用测试 CLI，只将两次 HTTP 读取改为本地 JSON 和真实发布包。手动触发安装版、便携版均从 beta.1 到 beta.2，确认框、退出、新托盘、文件版本、keep-installed 和 keep-portable 均通过。便携版另测启动约一分钟后自动提示并升级。两轮 PASS，启动器返回 0，客户端清零。未实测线上跨版、断电或 24 小时周期。SHA-256 依赖 GitHub 元数据，不提供独立发布者签名。
