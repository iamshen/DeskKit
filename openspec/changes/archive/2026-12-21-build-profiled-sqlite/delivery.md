# 原生 SQLite 发布训练
## 方案和边界

基线 1b3af8a。沿用 [SQLite 布局评估](../2026-12-21-profile-sqlite-layout/delivery.md) 的编译选项、版本、训练与兼容性要求。正式打包只接收已固定的 NuGet 原生文件和 SQLite 官方 3.53.4 源码 ZIP。使用 MSVC x64 /O1 /GL /LTCG 与控制流保护，先 /GENPROFILE，再 /USEPROFILE。版本资源和应用清单来自已固定的原始 DLL。四个 key/rekey 兼容导出与原包一致，返回 SQLITE_ERROR。没有新增数据库接口或扩展功能。

训练工具以 SDK 11.0.100 的单文件 C# 程序编译，仅在发布暂存目录内运行，调用生产 Widgets 与 Search 的读写、提醒下界与 FTS5 操作。最初仅两个组件搜索文档、一个文件查询时，在 Windows 22631 挂载四窗的 SQLite 驻留 851,968 B；增加两百条合成程序入口、短词和再次打开索引后 774,144 B。以上各一次，正式构建再包含提醒下界校验。[首次](initial.jsonl) · [扩充后](expanded.jsonl)

## 构建和验证

- 本地指定 DESKKIT_SQLITE_SOURCE 为已核验归档的独立构建成功。分别传入错误 ZIP 和未知 DLL 时失败，无发布输出。[拒绝记录](rejections.txt)
- 不设置变量，python -X utf8 -B scripts/package-portable.py --output <ZIP> 从官方站点取得匹配的源码，发布 App 与 CLI 的 win-x64 Native AOT。用 scripts/package-installer.py --version 1.0.17 --portable <ZIP> --output <MSI> --wix <WiX 4>。仅交付四项运行载荷和便携标识，训练运行库、配置数据与 PDB 未进入产品。离线和在线训练的计数可因数据与环境不同而改变，最终散列按实际包登记。[训练](training.txt) · [载荷](sha256.txt)
- dotnet test DeskKit.slnx -c Release 通过 57 项。pwsh -NoProfile -File tests/smoke/user-installer.ps1 -Msi <MSI> -Portable <ZIP> 完成行政解包和四项二进制比对。[测试](tests.txt) · [载荷核验](msi.txt)
- 以旧案 check-abi.py 检查 371 个导出名及序号、源码 ID、编译功能选项。仅编译器标识有差。通过 dumpbin 验证仅依赖 KERNEL32，CFG 表存在。check-interop.py 用相互独立的新库在正式新旧载荷间双向 seed / reopen，验证 WAL、FTS4、FTS5 trigram、RTree、事务和在线备份。[ABI](abi.txt) · [兼容读写](interop.jsonl)
## 正式安装回归

以 scripts/run-sandbox.ps1 调用[来宾脚本](run.ps1)，按 1.0.16 映射只读输入和独立空输出，在同一 Windows Sandbox 22621.3296 里跑全新安装、重开、卸载、旧版安装和原位升级。额外的 clean-sqlite.txt、before-sqlite.txt、after-sqlite.txt 分别提供新、旧、新发布 DLL 散列。升级脚本切换至 1.0.16 → 1.0.17。[实际安装散列](sqlite.txt) · [来宾状态](status.txt)

|便签|四窗合计 B|冷启动 ms|最慢像素 ms|退出|恢复 ms|
|---|---:|---:|---:|---|---:|
|文本|24457216|346.43|135.1158|正常|98.04|
|图片|24248320|250.20|135.4188|正常|96.55|
|图片|24236032|250.97|135.1024|强杀|59.73|
|文本|24084480|258.53|135.3612|强杀|77.94|
|文本|24461312|239.06|136.4397|正常|85.63|
|图片|24227840|257.68|135.2951|正常|77.94|

每轮均用无参数产品入口，非空文件格、便签、待办及月历可见，搜索和设置打开后关闭。总量为宿主与守护实际工作集相加。六轮均满足 25,000,000 B 与 500 ms。文件夹和文件的新增、删除和图标共 72 项均低于 200 ms。守护退出码全为 0。已保存图片重开可用 290.22 ms。升级后四窗 24,633,344 B、261.98 ms、恢复 84.66 ms。原数据库、PNG、布局、设置、额外文件和旧版记录一致。统一沙盒入口退出 0，启动器与客户端复查为零。[六轮](measurements.jsonl) · [图片重开](image-reopen.json) · [升级探针](verify-upgrade.py) · [旧版](before-upgrade.json) · [新版](after-upgrade.json)

结论限于上述安装态样本。没有将 22631 主机上的反复开闭、原生上下文菜单后以及长时间闲置判作同样达标。24H2+、真实混合 DPI 双屏、锁屏和热插拔没有新增实机证据。

## 22631 安全挂载

对同一便携包执行 tests/smoke/minimal-fence-residency.py --scope host --app <DeskKit.exe> --cli <deskkit-cli.exe> --rounds 3 --default-only --measure-refresh --output <JSONL>。退出 1。宿主与守护合计 21,172,224 / 21,184,512 / 21,172,224 B，冷启动 213.48 / 196.51 / 196.16 ms。最慢像素 184.5012 / 181.0226 / 206.0849 ms，第三轮暖文件夹新增提交 142.83 ms 后实际像素读回超线。该轮不能计为 M2 通过，另案追踪。三轮守护退出码 0。[原始读数](host-22631.jsonl)

提交 perf(release): train the native SQLite layout with isolated DeskKit queries
