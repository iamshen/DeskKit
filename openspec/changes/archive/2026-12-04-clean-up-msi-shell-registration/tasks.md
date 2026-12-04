## 验收

- [x] 基线真实卸载后，登录值和八个菜单命令仍指向已删除的程序，用户数据保留。
- [x] 重新发布 Native AOT、WiX 安装包和包内 x64 原生提交动作，核对 MSI 与便携 ZIP 四份载荷哈希。
- [x] 实际升级保留已启用选项。完整卸载清除本安装的命令，实际便携副本与混合级联的其他命令保留。
- [x] 安装 EXE 缺失时仍能卸载清除注册。故意触发的卸载回滚保留注册和程序，正常重试可清除。

以 `11f55b0` 原生 App 与 CLI 构建，SDK 11.0.100、WiX 4.0.6 与 MSVC x64。Windows Sandbox 来宾 build 22621。正常用户 MSI 安装后，从 Settings 常规页真实鼠标勾选两个开关并保存，退出应用后执行 msiexec。样本为隔离用户；本机正式宿主互斥与真实用户数据不参与。原 MSI 套件上下文见 [安装包子案](../2026-12-04-package-user-installer/tasks.md)。

- 基线 `1.0.0`，MSI SHA-256 `587321c19c8fafca17e71904e473b0cc7b196e7156342f6f696c869128b47c89`。卸载返回 0，EXE 删除且 AppData 哈希保持。登录值和八个桌面动词仍引用安装路径。[基线原始数据](baseline-uninstall.json)
- 中间候选使用 `FileRef` 引用已安装 EXE。来宾先移除此 EXE 再卸载，MSI 报 1721，退出 1603，CLI 和两类旧注册保留。[缺 EXE 回归](missing-file-ref.json)
- 最终 `1.0.1`、`1.0.2` 均为 5,361,664 B，SHA-256 分别为 `c4890660df906c676d83d8db860ae60081221fac85856731618cc19d83ff6a3a`、`ad47b6c8fd97e8a130e7a0463fdaaf7bf514d4483bd13a5beac0a97fd6a4b6eb`。两版用同一原生便携载荷。`tests/smoke/user-installer.ps1 -Msi <MSI> -Portable <ZIP>` 通过四文件 SHA-256、用户级 MSI 元数据、管理解包、原生 CLI 和 SQLite 验证。
- 安装 `1.0.1` 后升级到 `1.0.2`，两类已启用注册和数据均保持。完全卸载清除本安装的命令和四文件。还以不同路径的便携副本实际注册八项，再向该混合级联注入一项指向 MSI 的自有动词。卸载 MSI 后仅自有动词被清除，便携八项、登录值、程序和两份数据保持。另一轮在删除 DeskKit.exe 后执行 MSI 卸载，退出 0，两类自有注册清除。[最终来宾数据](candidate-uninstall.json)
- 测试专用 `1.0.3` MSI 在 `RemoveFiles` 后注入返回 1 的延迟动作，触发实际 MSI 回滚。强制失败返回 1603，四个运行文件、两类注册和用户数据保持，MSI 未执行清理提交动作。去掉注入属性后重试返回 0，并执行包内提交清理。[执行日志摘录](msi-cleanup-sequence.txt)

复测脚本 `python -X utf8 -B tests/smoke/installer-shell-registration-sandbox.py --msi <1.0.1> --upgrade <1.0.2> --portable <ZIP> --rollback <测试 MSI> --output <JSON>`。`--rollback` 使用测试专用包，额外动作的定义和执行序列见 [试验片段](rollback-fixture.md)。不要将试验动作加入正式安装包。
