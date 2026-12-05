Windows 11 22631，在临时便携资料库以真实 win-x64 Native AOT 月历预览启动，读取原生 ListBox 的 LB_GETCOUNT。原发行 e8efd56 展开、收起、收起期间删除一行再展开，分别为 12,000、12,000、11,999 行；候选为 12,000、0、11,999 行。没有把清除的行数换算成工作集收益。

App 与 CLI 真实 dotnet publish 成功；calendar-upcoming.py 验证几何、循环日程、排序、Tab 焦点、清空和新增行重新出现，Release 测试 57/57。复跑大库：将 tests/smoke 加入 PYTHONPATH，执行 python -X utf8 -B collapse-rows.py <App> <CLI> --expected-hidden 0。
