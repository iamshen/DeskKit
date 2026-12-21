# 四窗分配和只读设置流

提交信息 perf(settings): avoid buffering the same JSON twice

## 选择

基于 86127af，保持默认并发与 1,572,864 B Gen0 预算。首对测到 SettingsDocument.Read 在常规流程重复 12 次。JsonNode.Parse 按流读取，设置只读 FileStream 的 bufferSize 为 1 即可跳过其私有缓冲。保持现有共享方式、每次重新打开、解析和更新逻辑。写入流与锁不变。

诊断使用 512 条固定记录的进程内数组，退出前写出，各线程用当前线程累计分配做差，进程总量用 GC.GetTotalAllocatedBytes(true) 记录，均包含采样自身成本。仅分析 fourIdle 前的设置读取，异步分支按相同线程匹配起止标记。首组末次 PNG 因重开复用了输出名，仅剩重开数据，后续用独立 reopened.csv 保留该段。[首组](initial/measurements.jsonl) [完整同机对照](diagnostic/measurements.jsonl) [计算脚本](diagnostic/settings.py)

|同机诊断|设置 12 次 B|四窗累计 B|第 0 代收集|四窗工作集 B|可用 ms|
|---|---:|---:|---:|---:|---:|
|文本原版|64,720|941,752|0|25,604,096|528.83|
|图片改单行|14,416|1,020,856|0|25,673,728|257.12|
|图片原版|64,720|1,062,424|0|25,571,328|258.15|
|文本改单行|14,416|890,800|0|25,391,104|267.16|

每次读取减少 4,192 B，共减少 50,304 B，普通一次从 4,976 降至 784 B。工作集在两组中方向不同。首次诊断冷启动未达 500 ms，保留该行。首轮写连接创建到打开 21,168 B，后续约 1.75 KB。常规期并无自然 GC。未调整连接池与 GC。

## 图标与目录

对文件增删的读目录间隔单独插桩。11 次取工作进程中 6 次真正调用 Process.Start，单次占 46,976–47,992 B，复用时 GetWorker 仅 104 B。第一批 12 项图标解码结果读回占 50,960 B，单项约 4,480 B。后续目录枚举一般约 8–10 KB。约 60 KB 的间隔包含工作进程重启和消息交换。未延长图标进程的驻留期。[线程记录](icons/1-text-base.csv) [实际增删](icons/measurements.jsonl)

## 复跑

使用 .NET SDK 11.0.100。分支起点 86127af 应用 [分配补丁](diagnostic/alloc.patch) 可生成原版诊断，再改 SettingsDocument.Read 的只读流一行生成候选诊断。独立从 86127af 应用 [图标补丁](icons/icons.patch) 可生成包含候选的图标诊断。均使用 dotnet publish src/DeskKit.App -c Release -r win-x64。对照阶段在禁网、禁止剪贴板重定向的 Windows Sandbox 中安装 1.0.14 MSI，保留其他载荷、来宾目录和原有数据夹具。基于 tests/smoke 的 [来宾脚本增量](fixture.patch)，将 base.exe、lean.exe 映射到 C:\fixture，安装后先替换为与起始摘要相符的 base.exe，再运行 installed-image-note-performance.py --pairs 2 --sha256 <起始摘要> --output C:\results\measurements.jsonl。诊断额外在 installed-desktop-performance.py 的 visible_widgets 返回后调用 probe.send(tray,0x85CC,0,0) 标记四窗。图标诊断只跑首臂。每轮正常退出使探针写盘。本案实测不替代正式包的强杀恢复。

## 无插桩产品

全新工作树首次 --no-restore 缺少测试项目资产，恢复后 dotnet test DeskKit.slnx -c Release 通过 57 项。临时目录补测缺省文件、带 BOM 中文、不同长度跨缓冲更新、无效 JSON 及根类型。App win-x64 AOT 构建成功。 [测试](product/test.txt) [设置回归](product/settings-check.txt) [发布](product/product-build.txt)

无插桩对照采用同一 1.0.14 安装目录、正式 CLI、守护及 SQLite，逐臂更换 App。正式包 e54148 的文本／图片分别 25,698,304／25,690,112 B；候选 009c64 为 25,559,040／25,481,216 B，分别下降 139,264／208,896 B。每种场景一次，工作集受启动顺序影响。四臂可用 259.10–446.32 ms，恢复 92.80–112.30 ms，均保留实际格子像素刷新和正常退出。保留已验证的单行分配改进，25,000,000 B 仍未达标。[原始读数与完整摘要](product/measurements.jsonl)

首次搭建诊断来宾时配置中的斜线差异导致映射沿用了 1.0.14 临时输出，停止该次来宾后已改用解析后的完整路径，并在后续启动前校验独立输出。原临时目录的 install.log、stdout 和 stderr 已刷新，原六轮 measurements.jsonl、image-reopen.json 及 status.txt 保留。诊断只采用独立输出。
