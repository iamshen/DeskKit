# 交付

提交消息 `perf(notes): query one active note by primary key`。

原生便签在窗口尚未打开时以参数化 ID 读取单条活跃记录。点查和全量枚举共用 SQL 投影及 DesktopNote 字段映射，按原排序继续支持全量恢复、同步刷新和回收站列表。

## 构建与数据验收

Windows 11 22631.3296，.NET SDK 11.0.100。基线 `69ffa55` 和候选均执行 `dotnet publish src/DeskKit.App -c Release -r win-x64`，退出 0。基线 EXE SHA-256 `D79D20E7DA52EA2A4B5FA1941E1177DAF8442B93FF4BD95B55970DD9BE071FE8`，候选 `0DE1D8552F9CAE2330BDB30148894B3FA607A0809B8EBAA5F376D75AC599AAFF`。Release 解决方案构建 0 警告、0 错误，测试通过 57 项。

Native AOT 诊断用原来的 `List().FirstOrDefault(...)` 和现在的 `FindActive`，在同一个有 12,002 条活跃便签的库上用同一字段映射交错测试五对。SQLite `EXPLAIN QUERY PLAN` 返回 `SEARCH notes USING INDEX sqlite_autoindex_notes_1 (id=?)`。旧行的 SQL NULL 字段恢复原默认值，已删除和缺失 ID 均返回无记录。按大小写精确查找、恢复后图片顺序保持、点查和全量字段一致及全量排序均通过。

| 单次读取 | 原表达式 | 主键点查 |
| --- | ---: | ---: |
| 当前线程托管分配 | 21,387,864–21,394,824 B | 5,048 B |
| 读取和选取耗时 | 102.031–123.925 ms | 0.283–0.446 ms |

数字覆盖单张便签打开使用的存储调用。分配区间为当前线程累计分配增量。 主控独立复跑诊断退出 0。点查仍分配 5,048 B，耗时 0.281–0.491 ms。原表达式分配 21,387,864–21,394,904 B，耗时 99.200–128.271 ms。[SQLite 计划和五对原始输出](lookup-allocation.txt)

## 原生 Windows 操作

使用两份发布版启动真实桌面宿主的安全挂载模式，便携数据预置零个格子，启动完成后增加 12,000 条旁路便签与一张夹具。按相同顺序触发托盘新建、搜索原生编辑框回车、回收站恢复按钮，计时至对应 HWND 的正文编辑框可见且窗口能响应。搜索时间从结果已就绪后的回车开始。三对正反序均确认新建只出现空正文便签，搜索定位只打开所选记录。移动到回收站再恢复后，正文、两张可切换图像、图像顺序和原图字节都一致。各轮进程正常退出并保留原 Explorer 图标偏好。

| 打开动作 | 基线范围 | 候选范围 |
| --- | ---: | ---: |
| 托盘新建 | 124.91–146.67 ms | 29.48–30.29 ms |
| 搜索结果按回车 | 123.44–133.49 ms | 28.05–38.80 ms |
| 回收站恢复 | 125.74–133.22 ms | 22.54–28.63 ms |

既有 `note-windows.ps1` 使用候选发布版通过。两张便签重启后恢复原正文和窗口位置，验证了 PNG/DIB、图像像素、卷帘、尺寸和 MSAA。混合 DPI 在本机 96 DPI 环境不适用。此案的原生范围为 Windows 22631 安全挂载和隔离便签预览。[原生窗口逐轮数据](native-ui.jsonl)

## 复跑

从仓库根以 `dotnet publish <lookup-probe/NoteLookupProbe.csproj> -c Release -r win-x64 -p:DeskKitRepo=<仓库绝对路径> -o <隔离输出>` 发布并运行诊断 EXE。将 `PYTHONPATH` 指向 `tests/smoke`，以 `python -X utf8 -B <compare-note-lookup-ui.py> <基线 App> <候选 App> --peers 12000 --pairs 3 --output <新 JSONL>` 运行原生对照。两个 App 目录均需同版 `DeskKit.Guard.exe` 和 `e_sqlite3.dll`。
