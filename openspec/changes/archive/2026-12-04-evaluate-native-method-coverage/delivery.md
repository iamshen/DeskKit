# 官方工具原生方法覆盖和布局对照

两组无重叠的正式安全挂载配对均降低约 0.84 MB 四窗 EXE 驻留和约 0.89 MB 最终 EXE 驻留。暂保留为发布配置候选，实际 MSI 仍需主控以最新主线重新训练及验收。

## Visual Studio 官方覆盖

本机 VS Enterprise 18 的 `Microsoft.CodeCoverage.Console` 18.12.0-preview.26479.4 和 `static_covrun64.dll` 可做磁盘静态覆盖。给隔离的 win-x64 Native AOT 发布加 MSVC `/PROFILE`，明确关闭动态原生和托管仪表化。全模块静态处理成功，但 DeskKit 在正式启动入口首窗前以 `0xC00000FD` 退出。仅按仓库 C# 源文件筛选再次静态处理，启动仍在首窗前报非法指令并以 `0xC0000602` 退出。两次 XML 均产出，但未作为 GUI 训练输入。 [Visual Studio 静态覆盖命令](https://learn.microsoft.com/en-us/visualstudio/test/microsoft-code-coverage-console-tool?view=visualstudio)

## ILC 可达性训练

基于 `99189d8`，Windows 11 22631 x64、SDK 11.0.100。以 `dotnet publish src/DeskKit.App -c Release -r win-x64 -p:_InstrumentReachability=true -p:IlcGenerateMapFile=true` 加临时 MSBuild 项 `<IlcArg Include="--codegenopt:JitNoInline=1" />`。发布成功，响应文件确认 `--reachabilityinstrument` 及训练版关闭内联。训练版使用编译器自带可达性记录，发布对照无需改变产品裁剪或加载参数。 [.NET 11 可达性插桩源代码](https://github.com/dotnet/runtime/blob/v11.0.0/src/coreclr/tools/aot/ILCompiler.Compiler/Compiler/ReachabilityInstrumentationProvider.cs) · [JitNoInline 定义](https://github.com/dotnet/runtime/blob/v11.0.0/src/coreclr/jit/jitconfigvalues.h)

用 [窗口训练夹具](../../../../tests/smoke/native-layout-training.py) 运行两个新原生宿主，均使用隔离便携资料和正式安全挂载。第一轮验证实际格子的文件名与完整图标、便签和守护。第二轮还打开非空便签、待办、月历近期及搜索，确认结果、打开并关闭设置，再按托盘退出。记录位图前等同名的图标和 Recent 子进程都停止，使正常退出的主宿主最后写文件。两条命令分别输出 `PASS startup` 和 `PASS startup and four windows`。

由 [顺序生成器](../../../../tests/smoke/native-layout-order.py) 离线读取训练 COFF 对象的符号和重定位，将每个已执行令牌与唯一的实际机器码标记写入关联，再筛出真正存在于同源未插桩 map 的方法。遇到一对多时拒绝扩张命中。使用原方法顺序，将已命中的启动组和四窗新增组依次放在候选前段。位图没有调用次数或精确调用顺序；启动组也含正常关闭。 [COFF 重定位定义](https://learn.microsoft.com/en-us/windows/win32/debug/pe-format#coff-relocations-object-only)

| 路径 | ILC 位图命中 | 唯一对应训练方法 | 对应同源普通 ILC 方法 |
| --- | ---: | ---: | ---: |
| 启动 | 5,043 | 5,043 | 2,336 |
| 启动和四窗 | 6,116 | 6,116 | 2,931 |

普通 ILC 方法总数为 18,075，整体命中的 2,931 个方法中有 777 个机码长度不超过 64 字节。四窗相对启动新增 595 个可定位的方法，其中 148 个不超过 64 字节，并覆盖月历、待办和搜索的 `DialogProc`。上一轮间隔抽样只有 44 个。

## 未插桩配对

两份普通 EXE 均为 7,302,144 B。编译器 map 核对两份均为 18,075 个同名方法，候选 map 的前 2,931 个方法与训练文件完全一致。PDB 另核对实际成品的入口和三类 GUI 消息处理方法 RVA 均已移动，`Program.Main` 从 122016 移至 29104。 [原生符号位移](example-rvas.jsonl)

下表的工作集均为字节。两次均在 Windows 11 22631 上实际挂载文件格和守护，打开非空四窗，检查搜索结果、设置、文件增删与图标刷新，完成正常退出。首对的预览时段有另一项 AOT 工作，保留读数供审计，结论只采用干净反序和追加正序。

| 干净对照 | 发布物 | 首次主 EXE | 四窗主 EXE | 最终主 EXE | 四窗宿主与守护 | 最终宿主与守护 | 首次可用 ms | 刷新像素上界 ms |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 反序 | 基线 | 4,472,832 | 5,152,768 | 5,017,600 | 35,344,384 | 30,388,224 | 294.55 | 188.75 |
| 反序 | 候选 | 3,604,480 | 4,304,896 | 4,124,672 | 34,975,744 | 29,556,736 | 294.11 | 190.44 |
| 正序 | 基线 | 4,472,832 | 5,152,768 | 5,017,600 | 34,893,824 | 30,195,712 | 298.73 | 189.02 |
| 正序 | 候选 | 3,604,480 | 4,313,088 | 4,124,672 | 33,439,744 | 29,421,568 | 294.73 | 190.53 |

两个干净样本的四窗 `.text` 均少驻留 753,664 B。四窗合计减少 368,640 B 和 1,454,080 B，最终合计减少 831,488 B 和 774,144 B。候选的主机四窗工作集仍超过 25 MB。此轮原生图标偏好保持原样，实际安装和真实接管的绝对工作集待另验。 [原两对](ilc-layout-pairs.jsonl) · [追加正序](ilc-layout-clean-forward.jsonl)

## 复训和发布配置候选

1. 在同一源码提交和 SDK 中发布训练版与普通基线，均加 `-p:IlcGenerateMapFile=true`。训练版设置 `-p:_InstrumentReachability=true`，并仅给它加入上文的 `JitNoInline=1`。在重新发布前保留训练版 `DeskKit.obj` 和 `DeskKit.map.xml`。
2. 训练命令为 `python -X utf8 -B tests/smoke/native-layout-training.py --app <训练版 EXE> --cli <CLI> --reachability-output <startup.mprof>`。四窗流程另传 `--full` 并用另一个输出。
3. 运行 `native-layout-order.py --object <训练版 obj> --trainer-map <训练版 map.xml> --baseline-map <普通版 map.xml> --startup <startup.mprof> --full <full.mprof> --order <order>`。源码或 SDK 更新时重新训练，与新基线取精确交集，歧义令牌跳过。
4. 用 `native-layout-order.py --check --baseline-map <普通版 map.xml> --order <order>` 做预校验。旧顺序中的任一符号在新 map 缺失、顺序为空或有重复时返回非零，使用默认布局直到重新训练。由于 ILC 会忽略无法解析的名字，此检查用于阻止把部分生效的旧顺序当成有效发布。
5. 候选发布命令为 `dotnet publish src/DeskKit.App -c Release -r win-x64 -p:IlcGenerateMapFile=true -p:IlcOrderFile=<刚训练的 order>`。发布后再给同一校验命令传 `--candidate-map <候选 map.xml>`，核对完整方法集和实际顺序，再使用本次候选构建 MSI。

本次 [完整顺序](production-compare.order) 的 SHA-256 为 `3A371CB6868E54308132D0425EF1D2B2C1E75474FA2DBEADE371766BB363CD35`，只对应这里的 `99189d8` 原生编译。普通基线 EXE 为 `CD4E1DAFACD75D56022EAFDB076954A2F136015FD56AF67F8B01E8C01C0346C0`，候选为 `ADBD46929F93ABC453DB02D0BF89F12793BFECFD63975BEAD579CB0B56C7A601`。 [映射统计](baseline-training-summary.json)
