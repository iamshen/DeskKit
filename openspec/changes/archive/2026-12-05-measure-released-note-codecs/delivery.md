# 交付

提交消息 `test(perf): measure COM cleanup after note image decoding`。

## 结论

保留现有图片便签解码和资源生命周期。用真实 PNG 触达 WindowsCodecs 后，在有效 STA 的初次与延时 COM 清退均没有卸载该模块。原生窗口的缩略图、放大、调整大小及连续图片切换继续工作，宿主驻留差异没有稳定收益。保留 [候选补丁](codec-sweep.patch) 和复跑资料。

## 路径与环境

Windows 11 22631.3296，.NET SDK 11.0.100，从 `3557b3a` 试验。 `dotnet publish src/DeskKit.App -c Release -r win-x64` 退出 0。两组均用同一个 Native AOT 二进制，SHA-256 `2D6184A33B6939F7FCD8C783E9DE9FD06294CED914C48D698523427A662F187E`。候选由环境变量开启，测试进程独立，隔离只含合成 PNG 和暂存便签。

`NotePicture.Decode` 的 finally 先释放转换器、缩放器、帧、解码器和工厂，保留像素数组。诊断在 `Read` 返回并保有 OLE 拖放目标时验证 STA，然后用 `CoFreeUnusedLibrariesEx(1000, 0)` 标记，便签计时器至少隔 1,250 ms 调用第二次。连续解码把第二次复查推迟到空闲。调用计数在候选首次空闲为 2，连续切换完成时为 7，下一次空闲为 8，实际调整大小后空闲为 10。该 API 由 COM 判定未使用并执行清退，实验不显式卸载 DLL。[Microsoft COM 延时与清退规则](https://learn.microsoft.com/en-us/windows/win32/api/combaseapi/nf-combaseapi-cofreeunusedlibrariesex)

## 实测

复用 `tests/smoke/note-residency.py`，同一幅 1920×1080 PNG 进行两组正反序。两侧从缩略图到放大、卷帘、展开和关窗，WindowsCodecs 映像驻留始终为 520,192 B。宿主总驻留的关窗成对差为 −45,056、−4,096 B。[既有探针逐轮结果](residency-pairs.jsonl)

用两幅可读回中心色的 1920×1080 PNG 补三组对照。额外读取模块枚举及映像页。两侧空白便签均未映射 WindowsCodecs，首张 PNG 粘贴后均映射，之后从首次空闲到第二张粘贴、反复切换、改变尺寸、再次空闲与关窗均保持 532,480 B。首次空闲的宿主总驻留成对差为 +65,536、−53,248、+98,304 B，关窗成对差为 +16,384、+8,192、+57,344 B。异于既有探针的小幅差值跨不同阶段没有表现出模块清退。

| 原生事件 | 基线范围 | 候选范围 |
| --- | ---: | ---: |
| 首次粘贴 | 24.33–25.14 ms | 23.94–24.68 ms |
| 空闲后第二张粘贴 | 18.92–19.94 ms | 19.25–19.63 ms |
| 四次来回切换 | 8.88–9.97 ms | 8.73–10.19 ms |
| 调整尺寸后解码 | 10.67–10.86 ms | 10.60–11.22 ms |

通过同一原生便签 HWND 读回缩略图中心，第一张 RGB 为 `[201, 69, 131]`，第二张为 `[38, 166, 179]`。空闲、来回切换、重绘及调整尺寸后均读到预期像素。每轮关闭均销毁便签窗口且应用退出 0。发布版复核覆盖本机原生隔离预览，真实 MSI 和 Win11 24H2+ 留在已有交付矩阵中。[详细生命周期逐轮结果](lifecycle-pairs.jsonl)

## 复跑

在 `3557b3a` 应用 [候选补丁](codec-sweep.patch)，发布 win-x64 AOT。将 `PYTHONPATH` 指向仓库的 `tests/smoke`。运行 `python -X utf8 -B <compare_note_codecs.py> <DeskKit.exe> --original-smoke --pairs 2 --output <新 JSONL>` 复验既有探针，运行 `python -X utf8 -B <compare_note_codecs.py> <DeskKit.exe> --pairs 3 --output <新 JSONL>` 复验模块映射和像素。脚本自动按正反序切换候选环境。

Release 解决方案 57 项测试通过。OpenSpec 单案和归档后的严格验证通过。
