# 已发布 Native AOT 布局的覆盖复核

真实四窗训练的 6,116 个命中里，2,933 个在普通版有独立方法体，且名称、完整签名和泛型实例均匹配。其余 3,183 个在普通版没有可排序的独立方法体。此次没有形成新的发布候选，现有发布顺序与四窗 25 MB 的开放指标沿用。

## 精确方法身份

沿用 [d1ebcfd 的发布证据](../2026-12-04-publish-trained-app-native-layout/delivery.md)，产品源为 `991c0c5`，Windows 22631.3296 x64、SDK 11.0.100。保留训练位图、COFF 重定位和编译器响应文件，增加 ILC `--mstat:<路径>` 并将产物指向临时目录。普通版与训练版的 XML map 均重现原始文件的 SHA-256。第三版沿用普通条件，只加 `--codegenopt:JitNoInline=1`，没有可达性插桩或其关联开关。三次 ILC 均退出 0。

MSTAT 的 `Methods` 记录将每个元数据引用与 `.names` 表的原生名字关联。用 `System.Reflection.Metadata` 解码程序集、声明类型、调用约定、返回值、参数以及 `MethodSpec` 泛型实参，跨构建按完整身份匹配。将真实位图中的标记先用既有 [COFF 生成器](../../../../tests/smoke/native-layout-order.py) 归到训练方法，再比对三份 MSTAT。启动和四窗都没有检测到同名误配、重载名字漂移或多义身份。 [ILC MSTAT 输出器](https://source.dot.net/ILCompiler.Compiler/Compiler/MstatObjectDumper.cs.html)

| 流程 | 位图唯一命中 | 普通版身份精确匹配 | 仅无插桩禁内联版有方法体 | 禁内联版也无方法体 |
| --- | ---: | ---: | ---: | ---: |
| 启动 | 5,042 | 2,336 | 2,588 | 118 |
| 四窗 | 6,116 | 2,933 | 3,030 | 153 |

四窗未匹配项在训练版共 119,257 字节机码，其中 109,451 字节属于仅禁内联的差异。普通版可以在调用者内执行这些逻辑，也可能因不同编译期处理不保留对应的方法体。第三臂用于区分仅禁用内联能重现的差异，不作为发行配置。 [精确身份读数](identity-breakdown.json)

## 成品驻留页

取 [已验证的同载荷 App](../2026-12-04-publish-trained-app-native-layout/delivery.md)，EXE SHA-256 为 `A290B03516E06FD8465AF02FEB3A77B57502A1FA88D2DACE58AA652667D92FE1`。由现有 [组合探针](../../../../tests/smoke/mounted-host-performance.py) 使用正式安全挂载，实际打开非空桌面格、便签、待办、月历，搜索与设置打开后关闭。临时资料、正常守护和真实窗口流程均通过，正常退出后守护退出码 0，原生图标偏好读回原值。

在探针既有读数回调中先读原始工作集，再用 `QueryWorkingSet` 保留成品 `.text` 页的 RVA。离线用 DbgHelp `SymEnumSymbols` 读取匹配 PDB，18,101 个方法名称全部与 ILC 尺寸表对应。用符号 RVA 与 ILC 方法长度得出 4 KiB 页的跨度。单轮首次及四窗前各静置 1 秒。

| 阶段 | .text 驻留页 | 含训练已排序方法 | 仅含未排序 ILC 方法 | 其中有未排序泛型实例 | 无 ILC 方法跨度 |
| --- | ---: | ---: | ---: | ---: | ---: |
| 首次静置 | 418 | 147 | 212 | 154 | 59 |
| 各窗关闭后最后一次静置 | 529 | 178 | 271 | 179 | 80 |
| 四窗同时可见 | 546 | 178 | 288 | 183 | 80 |

四窗的 183 页合计 749,568 字节，页内可同时包含多个有实例或无实例的方法。此数是页范围，经由运行后驻留读出，无法单凭它确定执行的方法或可减少的字节。 [页数据](resident-pages.json) · [符号计数](resident-symbol-summary.json)

## PGO 及既有抽样

本机 stock ILC 的 `--help` 明确支持 `--mibc`，发布 targets 可通过 `IlcPgoOptimize` 供给 MIBC。编译器的可达性记录基于模块和 ECMA 方法令牌，跳过非 `EcmaMethod` 体。官方 `dotnet-pgo` 的轨迹转换流程依赖 JIT/R2R 事件和 MethodDetails，而 Native AOT 的 CPU 抽样需要成品符号解释指令位置，缺逐方法 rundown。即使采用官方方法清单生成 MIBC，清单本身也不提供真实运行覆盖。未定位到本配置能同时覆盖短调用、提供原生泛型实例身份的官方轨迹路径。 [ILC MIBC 入口](https://github.com/dotnet/runtime/blob/v11.0.0/src/coreclr/tools/aot/ILCompiler/Program.cs#L325-L332) · [可达性插桩](https://github.com/dotnet/runtime/blob/v11.0.0/src/coreclr/tools/aot/ILCompiler.Compiler/Compiler/ReachabilityInstrumentationProvider.cs#L41-L59) · [dotnet-pgo 工具](https://github.com/dotnet/dotnet/tree/main/src/runtime/src/coreclr/tools/dotnet-pgo) · [Native AOT 抽样符号化](https://github.com/dotnet/runtime/issues/92734)

既有 [CPU 抽样与成品 PDB 对照](../2026-12-04-evaluate-aot-image-layout/delivery.md) 的单次短生命周期取得 81 个地址、69 个 PDB 符号及 44 个 ILC 名称。夹具汇总了活跃指令位置及以指令模式验证的候选栈返回地址，两个来源没有逐项保留。成品 PDB 实际核实入口及消息循环发生位移，但两对四窗 EXE 只分别减少 4,096 字节和持平，进程合计一升一降。它证明可获得部分精确 RVA，这批证据无法证明新的真实实例序列可重复，故本案未重复相同排序或发布新 MSI。

提交消息 `test(perf): 核对原生布局训练缺口`。
