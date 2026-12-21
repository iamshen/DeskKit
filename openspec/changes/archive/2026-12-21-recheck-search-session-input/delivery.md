test(search): compare dedicated session input with pooled commands
## 同源三臂

基线 8128596，应用 [诊断补丁](diagnostic.patch)（git apply --unidiff-zero），SDK 11.0.100 运行 dotnet publish src/DeskKit.App -c Release -r win-x64。首次生成的产物未包含专用线程，已排除。更正 UTF-8 补丁生成后确认重新执行 Generating native code，诊断 EXE SHA-256 9FFDB40208657FC86E8375E073FE41B294BD2519DD445F0A67AD10CFC12E38E6。沿用 86127af 便携包中的 CLI，目录不含 portable.flag。

Windows Sandbox 22621 禁用网络及剪贴板共享。将同一应用目录和 tests/smoke 的 Python 脚本分别只读映射至 C:\fixture\app 和 C:\fixture\tests，Python 3.13 只读映射到 C:\python，空目录可写映射到 C:\results。执行 [来宾脚本](run.ps1)。Alt+X 到真实列表出现便签结果按上界计。搜索开启与四窗合计均包含进程树，包含守护。四窗前已执行真实焦点移出、回车打开便签和待办、Escape、设置开关。此路径重开搜索四次，区别于标准安装测量。

|方式|首次结果 ms|失焦退出 ms|搜索静置 B|四窗 B|关闭三组件后 B|
|---|---:|---:|---:|---:|---:|
|宿主|95.35|19.63|32948224|27295744|26566656|
|线程池|1404.60|25.19|47030272|24739840|24731648|
|专用|1521.77|24.93|47087616|25014272|25014272|
|专用|1640.87|22.62|46964736|25288704|25288704|
|线程池|1625.98|27.16|47095808|24944640|24915968|
|宿主|86.15|17.13|32432128|27570176|26820608|

搜索另开进程使四窗合计降低 2.28 至 2.63 MB，但搜索开启时多约 14 MB。专用线程未消除延迟。全部六次自动失焦退出，文档、程序和最近文档均有匹配，宿主正常退出后守护返回 0，图标和偏好恢复，无残留恢复文件。[逐轮记录](rows.jsonl) · [退出码](status.txt)
## 本地磁盘复查

将同一发布物复制到来宾 C:\LocalApp，换用[分段脚本](local/search-process-residency-sandbox.py)与[来宾入口](local/run.ps1)。三臂首次结果 95.17 / 1389.54 / 1404.78 ms。独立进程两臂首次出现窗口分别用去 1328.28 / 1340.91 ms，获焦后到结果为 61.24 / 63.85 ms。随后三次呼出中每臂都有快慢差异，宿主自身也有一次超过一秒。[12 次交互](local/timing.jsonl) · [恢复与四窗](local/rows.jsonl)
## 窗口创建分段

每轮外部脚本在调用热键前记录 QueryPerformanceCounter。两个进程在相应调用前后记录 Stopwatch 时间戳及频率。对应目录各自从 8128596 应用 diag.patch（--unidiff-zero），替换脚本，沿用 local/run.ps1。标记写入映射目录有额外成本，阶段差值含标记开销。仅定位长停顿。用同一行 timing.jsonl 的 host 和 pid 选择 clock-进程号.txt，计算（标记时间戳减 qpc）× 1000 ÷ 频率。

- [分段诊断](phases/timing.jsonl) App SHA-256 7B1A38A4541CFD1CB7EE118B382536CB8EB3187028FFE31ECA4B4195DC50570B。独立进程 7128、6992、3584、6088 的 dialog 到 controls 约 1076、1154、975、1155 ms，覆盖 CreateDialogIndirectParamW。3584 对应宿主另有约 516 ms 才到启动进程的标记。宿主内 6588 第四次调用到 requested 约 991 ms，窗口创建只用 6 ms。不能把所有慢调用都归因于同一原因。
- [移除对话框所有者的专用线程诊断](unowned/timing.jsonl) App SHA-256 133959A8CD5B60883A41630AD59D66CDE4D544A2EF58F7622400A0D0F1C5C33B。前 3 次约 108–112 ms，第四次约 1262 ms，其中创建对话框占 1164 ms。四窗 25,812,992 B。两组均正常退出并恢复桌面。移除所有者未解决长尾。
- 保留当前宿主内搜索，未向产品加入诊断分支。另需追查原本宿主内打开待办后立即再呼出搜索时的偶发等待。安装版静置和恢复仍独立验收。
