# 对照真实交互驱动的 Native AOT 映像布局

排序真实改变了机器码位置，但没有稳定减少全功能工作集。四窗时两对都少驻留 16,384 字节代码，整个 EXE 分别少 4,096 字节和持平，进程合计一增一减。保留原产品发布配置，25 MB 指标继续开放。

## 工具链

既有 `7ae383e` 的同源 Size 对照使最小映射格加守护的工作集从 22.13–22.33 MB 升至 23.32–23.41 MB。该结果独立于本案的显式符号排序。

本案基于 `a19045c`，Windows 11 22631 x64、.NET SDK 11.0.100。App 和 CLI 的 Release win-x64 Native AOT 发布成功。基线和候选的产品源、裁剪与诊断符号配置相同，候选增加 `IlcOrderFile` 和 `--file-layout:MethodOrder`。SDK 将 `IlcOrderFile` 写入响应文件为 `--order` 和 `--method-layout:explicit`。[.NET 11.0.0 的 ILC 入口](https://github.com/dotnet/runtime/blob/v11.0.0/src/coreclr/tools/aot/ILCompiler/Program.cs)

从临时便携资料启动实际桌面宿主，再执行非空格子、便签、待办、月历、搜索和设置的组合。诊断线程采集该次子进程的指令位置和紧跟调用指令的候选栈返回地址，共获得 81 个不同地址、69 个 PDB 符号。短操作可能未被捕获。所有训练产物留在本机，训练耗时与内存不纳入 A/B。

两份 EXE 均为 7,296,000 字节。训练列表中 44 个名字匹配 ILC 的 18,059 个方法集合，方法集合未变。PDB 中 `Program.Main` 的 RVA 由 121696 移至 5168，主线程与桌面消息循环入口也移动到前段。编译器 map 的非方法节点列表发生重排，但 PDB 抽查的嵌入元数据、资源、类型映射、异常处理数据及快速搜索泛型字典的 RVA 均相同。方法已经重排，数据页布局以实际 PE 与驻留观察为准。

- 基线 SHA-256 `6031E8E2E6D8431056EED02D8C265B82751D43D75B7B428F0D778D61B0BB2086`
- 候选 SHA-256 `A081C166A4D50DDCE973534B851B2616DEF3E02559992EE058972F399B13601E`

## 复跑

先对同一提交执行 `dotnet publish src/DeskKit.App -c Release -r win-x64 -p:IlcGenerateMapFile=true -o <baseline>` 和 `dotnet publish src/DeskKit.Cli -c Release -r win-x64 -o <cli>`。运行 [测量脚本](../../../../tests/smoke/aot-image-layout.py) 时均传 `--baseline <baseline/DeskKit.exe> --cli <cli/deskkit-cli.exe>`，以 `--train <order> --rounds 1 --output <training.jsonl>` 生成顺序。用 `-p:IlcOrderFile=<order> -p:CustomAfterMicrosoftCommonTargets=<image-layout.targets>` 同源发布候选，保留基线目录。

候选发布的临时 MSBuild 导入为

```xml
<Project>
  <ItemGroup Condition="'$(AssemblyName)' == 'DeskKit'">
    <IlcArg Include="--file-layout:MethodOrder" />
  </ItemGroup>
</Project>
```

加 `--candidate <candidate/DeskKit.exe> --verify-order <order> --output <rvas.jsonl>` 对比两个 PE 的实际符号位置。性能采集只传 `--candidate <candidate/DeskKit.exe> --rounds 2 --output <pairs.jsonl>`，以反序配对新进程。测量走正式安全挂载，真实窗口、守护、交互和文件像素均保留，原生桌面图标偏好保持原样。

共享采页模块重组后，已用这两个原始 AOT 产物 [复跑采页](../2026-12-04-fix-layout-probe-page-import/delivery.md)。

## 配对结果

四轮用新的进程和资料目录。在首次、四窗与最终静置三个采样点，每次只发现宿主及 1 个驻留守护。用 Windows 原始工作集和主 EXE 页归属进行如下比较，工作集单位为字节。最终为关闭各小组件并静置后取得的最后一次读数。实际托盘打开关闭、搜索结果、不重叠四窗，以及退出后守护收尾均通过。

| 对照 | 版本 | 冷进程可用 ms | 首次进程合计 | 首次 EXE | 四窗进程合计 | 四窗 EXE | 最终进程合计 | 最终 EXE |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 基线 | 306.29 | 27,701,248 | 4,501,504 | 35,663,872 | 5,152,768 | 30,912,512 | 5,107,712 |
| 1 | 候选 | 298.89 | 27,680,768 | 4,476,928 | 35,921,920 | 5,148,672 | 31,100,928 | 5,074,944 |
| 2 | 候选 | 296.69 | 27,668,480 | 4,476,928 | 35,024,896 | 5,152,768 | 31,010,816 | 5,111,808 |
| 2 | 基线 | 300.69 | 27,840,512 | 4,501,504 | 35,860,480 | 5,152,768 | 31,457,280 | 5,107,712 |

首次 EXE 两对均减少 24,576 字节。四窗 `.text` 为 2,932,736 → 2,916,352 字节，`.rdata` 四轮均是 1,556,480 字节。最终 EXE 工作集变化为 −32,768 和 +4,096 字节，进程合计变化为 +188,416 和 −446,464 字节。四窗进程合计变化为 +258,048 和 −835,584 字节。四轮的文件增删和图标刷新像素观测上界均低于 200 ms。此轮未运行 MSI 或实际接管原生图标的来宾流程，也未清理主机文件缓存。 [逐阶段原始测量](pairs.jsonl)

## 另一个映像成本

四轮的四窗阶段，`e_sqlite3.dll` 均驻留 1,286,144 字节。产品当前的搜索语句在系统 `winsqlite3.dll` 3.34.1 上实际创建 FTS5 trigram 表失败，SQLite 返回 `no such module: fts5`。发行包的 `e_sqlite3.dll` 3.53.4 在内存库创建同表、写入及查询均成功。连接池已关闭。系统自带 SQLite 无法直接替换发行包中的搜索依赖。
