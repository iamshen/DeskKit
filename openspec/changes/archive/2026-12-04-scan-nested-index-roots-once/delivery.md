# 交付

提交消息：perf(search): scan explicitly nested index roots once

基线 b4ffa7b，Windows 22631，SDK 11.0.100。measure-refresh.cs 用 net11.0-windows 的 Release 控制台工程引用 src/DeskKit.Search/DeskKit.Search.csproj 编译，分别对基线及候选构建，把两个 exe 与输出 JSON 路径传给 compare-nested.py。计时包含打开 SQLite 与当前索引刷新，在进程内读 Stopwatch。每次读回表中完整路径与目录标识，逐条核对全部 6,006 行。文件保存在临时目录。

两臂预热后的三对重叠范围（父、子、孙目录）耗时分别为 88.93→56.10、88.42→55.22、89.96→54.41 ms。无重复扫描的控制范围耗时为 57.78→59.07、56.05→56.42、56.09→57.53 ms。这里的隐藏目录仅由显式根收录。两轮原始文件分别为 first-run.json（仅基线预热）与 refresh.json（两臂预热）。实测时延是本地索引刷新，不用于判断四窗工作集或热键冷启动。另从不含诊断的 AOT 应用原生设置和查询入口验收。
