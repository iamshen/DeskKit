# 实测

提交信息 test(perf): compare Native AOT identical method folding
## 安装对照

基于 ab1aca7，SDK 11.0.100，执行 dotnet publish src/DeskKit.App -c Release -r win-x64，两次均实际生成原生代码并成功。第二次增加 -p:IlcFoldIdenticalMethodBodies=true。Compare-Object 比较 DeskKit.ilc.rsp 唯一差异是 --methodbodyfolding 从 generic 到 all，保留 --stacktracedata:frames 和 win-x64.order。程序从 7,460,352 B 减至 7,290,368 B。

两臂均用 86127af 便携包，仅替换 App，用 scripts/package-installer.py --version 1.0.15 --portable 与 WiX 4 打包。沿用[组合对照](../2026-12-21-measure-shell-sqlite-combination/delivery.md)的三个探针（逐个 SHA-256 一致）、run.ps1 -Pairs 2 和禁网、禁剪贴板映射。Windows Sandbox 22621 无参数启动，非空四窗可见、搜索和设置已关闭，合计含守护。像素列为每轮四组增、删与图标更新的最大上界。

|范围|宿主映像 B|宿主 B|守护 B|合计 B|原生菜单关闭后合计 B|可用 ms|像素 ms|恢复 ms|
|---|---:|---:|---:|---:|---:|---:|---:|---:|
|generic|4067328|23289856|2428928|25718784|35610624|351.74|134.785|正常 77.06|
|all|4124672|23269376|2203648|25473024|44826624|277.06|134.689|正常 69.07|
|all|4145152|23052288|2199552|25251840|35201024|280.88|135.244|强杀 93.61|
|generic|4091904|23412736|2203648|25616384|35377152|326.55|135.829|强杀 54.60|

四次守护退出 0，图标状态与启动前一致。两对 all 映像分别多驻留 57,344 和 53,248 B。合计较低，但第一对中 225,280 B 来自守护差异，候选两次都超出 25,000,000 B，菜单后首对还高出约 9 MB。保留默认折叠，避免扩大共用地址对堆栈归因的影响。实验未包含后续管道改动。

[原始页与交互](measurements.jsonl) · [载荷](payloads.json) · [运行状态](status.txt)
