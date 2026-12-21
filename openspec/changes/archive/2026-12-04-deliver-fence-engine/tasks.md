## 1. 格子功能

- [x] 2.1 [目录枚举与实时监听](../2026-12-04-observe-desktop-directories/tasks.md)。原生 CLI 枚举临时用户和公共目录样本，验证一级枚举、创建、改名、删除及突发合并。
- [x] 2.2 [布局存储与按屏恢复](../2026-12-04-persist-fence-layout/tasks.md)及[设备身份](../2026-12-04-fix-monitor-device-id/tasks.md)。便携 CLI 保留未知字段和另一分辨率布局，原生 Win32 设备名读回与程序一致。
- [x] 2.3 [硬件格子绘制](../2026-12-04-render-desktop-fence/tasks.md)及[视图排序](../2026-12-04-select-fence-view/tasks.md)。浅深主题、透明度、真实图标、网格与列表均有实测，视图及排序按格保存。
- [x] 2.4 [创建和映射](../2026-12-04-manage-fence-mappings/tasks.md)、[位置锁定](../2026-12-04-position-fences/tasks.md)、[折叠和贴边隐藏](../2026-12-04-collapse-and-hide-fences/tasks.md)。原生预览覆盖八向缩放、重启保存、三边 4 DIP 命中、零透明度触条及原文件保留。
- [x] 2.5 [格子标签](../2026-12-04-manage-fence-tabs/tasks.md)及[隐藏恢复](../2026-12-04-toggle-desktop-fences/tasks.md)。原生窗口合并、切换、拆出、重启和隐藏期布局重建通过。双击判定有单测，物理输入在下方另列。
- [x] 2.6 集成发布和本机隔离实测。合计静置低于 20 MB，文件名与删除的像素同步上界低于 200 ms，恢复协议及原文件完整性通过。

## 2. 集成实测

Windows 11 x64 22631、单屏 96 DPI、.NET SDK 11.0.100。发布来源 `0ca6453`。`dotnet build` 0 警告和 0 错误，`dotnet test --no-build` 通过 41 项。App 和 CLI 的 `dotnet publish -c Release -r win-x64` 均退出 0。主程序 5,540,352 B，守护 7,168 B，CLI 5,016,064 B。

- `directory-catalog.ps1` 的双根更新为 113 ms，无重复根或更新。`layout.ps1` 保留未知字段、其他分辨率及损坏文件的原始字节。`layout-display-device.ps1` 从 AOT 枚举与 Win32 读回同一 `DISPLAY113`。
- `fence-render.ps1 -RequireHardware` 四种样式均命中硬件路径并读回真实文件夹图标。`fence-mapping.ps1` 验证系统目录选择、进入、返回、隐藏恢复、解除映射且临时原文件保留。`fence-position.ps1`、`fence-tabs.ps1`、`fence-rollup.ps1` 复验窗口移动缩放、重启、原生标签合并和拆出、卷帘折叠、三边热区。
- `python tests/smoke/fence-refresh.py --cold-rounds 2 --warm-rounds 3` 退出 0。新增名称、删除、原生图标的最迟帧提交分别为 123.4、115.8、187.6 ms。名称和删除的外部像素采样上界为 189.6、188.2 ms。图标的外部采样上界最高 231.0 ms，提交时间与像素轮询分别记录。快速增删合并为空帧，107.3 ms。[刷新子案](../2026-12-04-reduce-fence-refresh-latency/tasks.md)
- 用 [组合采样脚本](measure-preview-and-guard.ps1) 测原生隔离预览和真实守护。样本有真实托盘、一个 12 文件映射格、目录监听和守护握手，静置 5 秒后累加各进程的 `WorkingSet64`。宿主/守护/合计三轮依次为 16,162,816/3,592,192/19,755,008 B，16,150,528/3,579,904/19,730,432 B，16,265,216/3,584,000/19,849,216 B。[原始合计对照](../2026-12-04-reduce-m2-resident-memory/tasks.md)、[COM 生命周期减量](../2026-12-04-defer-desktop-com-apartment/tasks.md)
- `icon-watchdog.ps1` 验证释放、隔离宿主强杀后的恢复入口、损坏快照拒绝及错误创建时间不确认握手。真实 Explorer 接管与恢复既有证据见 [M1 恢复子案](../2026-12-04-recover-desktop-icons/tasks.md)。前案另有正常宿主便携空布局的挂载、管道与退出实测，图标状态保持原样。[正常宿主验证](../2026-12-04-defer-desktop-com-apartment/tasks.md)

## 3. 实机补验

- [x] 2.7 以用户 MSI 在 Windows Sandbox 22621 安装，从正常入口复验实际格子、Explorer 图标接管、宿主及守护合计工作集。[完整安装证据](../2026-12-04-measure-installed-desktop-host/delivery.md) 和[较新 MSI 对照](../2026-12-04-reduce-visible-widget-residency/delivery.md) 均读回原生列表和图标偏好，正常、强杀退出后均恢复。较新候选三轮首次静置为 21,676,032／21,663,744／21,651,456 B，四窗为 27,701,248／27,262,976／27,525,120 B。这里只验收真实挂载、测量与恢复，20 MB 仍由 2.9 跟踪。
- [ ] 2.8 Explorer 空白双击与混合 DPI 双屏操作。
  - [x] 在 Explorer 空白处使用系统鼠标输入双击。两个格子及其文件名和图标同步隐藏、恢复，正常退出和强杀后原生桌面均恢复。
  - [ ] 两块不同 DPI 的实际屏幕间拖动格子与显示切换。此次来宾仅 1 屏，两个格子均为 96 DPI。

### Explorer 双击与退出恢复

`abbf663`、SDK 11.0.100 的 win-x64 Native AOT 发布通过，DeskKit.exe 为 7,294,464 B，SHA-256 为 `cd07344257e6fb506b6ed914be50fbd546fcc7da4396a40783b2bce58b6e4625`。在 Windows Sandbox 22621 用正常非便携入口挂载两个含临时文件的格子。运行 `python -X utf8 -B tests/smoke/desktop-double-click-sandbox.py --app <EXE> --output <JSON>`，通过 `WindowFromPoint` 确认点击 `(569, 780)` 命中实际 Explorer 的空白 `SHELLDLL_DefView`，再向来宾输入桌面发送鼠标按下和释放。每轮单击保持两个格子，第一组双击隐藏，第二组重新显示；两个格子的文件名和 Shell 图标像素哈希均与隐藏前一致。

正常退出轮从两个格子隐藏时退出，强杀轮从两个格子可见时终止。两轮退出前原生列表均在宿主接管下隐藏，退出后 Explorer 原生列表恢复可见、偏好恢复、守护返回 0、恢复记录清除，两个源目录及文件哈希保持原样。来宾回执为 `PASS`。[双击和恢复原始记录](desktop-double-click-abbf663.json)

## 4. M3 入站 OLE 后的同口径对照

[零便签最小实际 MSI 部署](../2026-12-04-measure-minimal-fence-deployment/delivery.md)在 Windows Sandbox 22621 默认设置、一个十二文件映射格和实际守护的三轮均低于 20 MB，正常与强杀恢复通过。同一原生二进制在 22631 主机安全挂载三轮仍超出，2.9 继续跟踪。

- [ ] 2.9 `b07f5d2` 上启用映射格入站后，原组合脚本三轮为 22,081,536 / 21,950,464 / 21,954,560 B。当前功能组合超出 20 MB；早前 2.6 数值保留为历史实测，需在保留 `RegisterDragDrop` 的条件下复验。[入站验证及驻留对照](../2026-12-04-drop-files-into-mapped-fences/tasks.md)

  `6ba8347` 同源重测保留标准入站 OLE、默认冲突扫描和零轻办公窗口。22621 实际 MSI 三次静置为 17,461,248 / 17,199,104 / 17,100,800 B，22631 安全挂载为 22,392,832 / 22,437,888 / 22,519,808 B。冷暖新增、图标与删除的真实像素上界全部低于 200 ms，正常/强杀恢复均通过。22631 继续跟踪可见分层窗口的私有页，预算仍开放。[当前最小映射格实测](../2026-12-04-remeasure-m2-mapped-fence/delivery.md)

  1.0.13 正式 ZIP 在 22631 安全挂载三轮为 21,184,512／21,225,472／21,229,568 B，均低于 23,000,000 B。实际文件与目录的冷暖增删和 Shell 图标像素最慢 195.2273 ms，正常、强杀后守护归零且偏好一致。20,000,000 B 优化目标保持开放。[1.0.13 官方 ZIP 复验](../2026-12-05-verify-1013-minimal-fence/delivery.md)
  1.0.14 正式 ZIP 在 22631 安全挂载三轮合计 21,200,896／21,188,608／21,188,608 B，最慢实际像素 194.1773 ms，正常及强杀后守护退出 0。20,000,000 B 优化目标仍开放。[1.0.14 官方 ZIP 复验](../2026-12-21-verify-1014-minimal-fence/delivery.md)
  1.0.15 正式 ZIP 三轮合计 21,266,432／21,184,512／21,250,048 B，最慢真实像素 190.4543 ms，正常及强杀后守护退出 0。[实测](../2026-12-21-verify-release-e2d938c/delivery.md)
