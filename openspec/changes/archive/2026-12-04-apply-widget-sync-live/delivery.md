feat(widgets): 运行中应用无冲突的轻办公快照

Windows 11 22631、.NET SDK 11.0.100，两个隔离资料目录和两个隔离共享目录。普通入口复制 Native AOT 发布产物并配置临时便携零格子；运行中用实际 ZIP 原子改名触发 Windows 目录通知。接收进程未重启。

- `dotnet build -c Release --nologo` 成功，0 警告、0 错误。`dotnet test -c Release --no-build --nologo` 通过 49 个用例。
- `dotnet publish src/DeskKit.App -c Release -r win-x64 --nologo` 和 `dotnet publish src/DeskKit.Cli -c Release -r win-x64 --nologo` 成功，生成实际原生 EXE。
- `python -X utf8 -B tests/smoke/widget-sync-live.py --mounted` 和不带 `--mounted` 的独立窗口模式均通过。原生读回已打开的便签、待办、月历和搜索，月历编辑、待办草稿和便签输入法组合延后导入。保持活动 WAL 读事务时成功导入，旧读事务仍见旧页，结束后可见新版本。另一连接的竞争写入提交后保留本机内容，源端快照仍完整，同时读回两份旧库恢复副本。
- `python -X utf8 -B tests/smoke/widget-sync.py` 和 `python -X utf8 -B tests/smoke/widget-sync-watch.py` 通过。覆盖原图、既有离线恢复模拟、切换监听、重启补偿及版本冲突。

实际云盘断网、恢复与第二台设备留在 M4 父案。正常产品入口保留便签回收站软删除、待办和日程记录；外部直接删库或清空已建立检查点的数据库属于本次未覆盖的历史同步边界。对扩展表结构不一致的现有库，保留两端并报告其结构冲突。
