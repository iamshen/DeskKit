# 任务

- [x] 1.1 交付同步目录配置、不可变快照、安全导入和冲突保留。验证 Native AOT、真实设置窗口和独立隔离的本机数据。

## 验收证据

- Windows 11 企业版 22631、.NET SDK 11.0.100。`dotnet build DeskKit.slnx --nologo` 退出 0，0 警告、0 错误；`dotnet test DeskKit.slnx --no-build --nologo` 通过 41 项；App 及 CLI 的 win-x64 Native AOT 发布均退出 0。
- `python -X utf8 -B tests/smoke/widget-sync.py` 退出 0。通过真实设置窗口在三个隔离数据目录发布和导入快照。源 SQLite 保持 WAL 连接时独立备份包含已提交旧表，便签原图、待办和日程读回。
- 首次导入、稍后更新、本机原库保留、双方改动保留、登记后本机再改导致取消导入、其他设置/布局/同步文件原样均通过。手动检查与下次启动导入已实测，目录监听由后续独立变更处理。
