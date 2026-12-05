# 交付

提交消息 `fix(search): close Recent worker streams after each request`。

## 真实窗口与管道

[纯文本四窗诊断](../2026-12-05-measure-text-widget-cycles/delivery.md)发现正常宿主反复打开搜索后每次保留一条管道。SQLite 及四窗静置另有独立口径。Recent 读取成功时父端已访问 `StandardOutput`，`Process.Dispose` 仍留下流。现于启动后显式拥有输入和输出底层流，成功写完关闭输入发出 EOF，异常或取消按作用域释放管道，并保留现有进程终止与回退。

Windows 11 22631、SDK 11.0.100。基线 `7623fd1` 原生 EXE SHA-256 为 `C73F3CF542776710C27D04D837A80898B5346011C84595C8B53BEF8F6D0FF77E`，首轮候选为 `FB78AFA16FB2BC38B3BA91F3B55BEB4CB9BA0D402F498374A7DE445DEFDE00EA`。隔离 Recent 目录包含 128 份来自同一临时原文档的系统快捷方式。先查询本地历史初始化面板，再以第一次真实系统 Recent 读取后的集合为观察基准。首次系统读取前四臂管道均为 0，之后基线两臂各 2、候选两臂各 1。ABBA 每臂再做八次实际查询，逐次验证同一查看结果、关窗、子进程退出及管道。两臂基线每次增加一个不同的管道，共 8 个；两臂候选每次都回到同一管道集合。[原始句柄序列](recent-abba.jsonl)

## 写入错误与调用方取消

独立 Native AOT 夹具链接产品的 `RecentShellCommand.ReadAsync` 和实际数据类型，给输入端发送 11,766 字符路径。测试子进程分别在读取前退出，或等候调用方取消。原来用于验明 `Close` 尚未运行的插桩只在该诊断编译中存在。两种模式的四次调用均处于 `Close` 之前，提前退出以 IOException 回退，调用方取消以 OperationCanceledException 返回。两种模式的基线管道总数均为 3→5→6→7→8，候选均在首轮 3→4 后保持 4，保留同一个初始化管道。初次夹具编译缺少链接的 RecentDocument 定义，补齐产品文件后两个诊断 AOT 发布均成功。[写入边界原始记录](write-edges.jsonl)

现有 `recent-worker.py --app <候选>` 退出 0，验证一进程一请求、真实 Shell 路径、关闭搜索取消暂停的读取器、超时保留本地历史，以及子进程自持的读取期限。

## 复跑

将 `tests/smoke` 加入 `PYTHONPATH`。发布两份 App 后运行 `recent-pipes.py --baseline <基线EXE> --candidate <候选EXE> --out <新 JSONL>`。独立写入验证从仓库根运行 `write-edge-probe.py --baseline 7623fd1 --out <新 JSONL>`，脚本在临时目录分别生成两个 Native AOT 夹具。
