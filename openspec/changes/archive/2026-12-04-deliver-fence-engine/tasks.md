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

## 3. 实机待验

- [ ] 2.7 完整挂载并接管 Explorer 后，使用隔离桌面、实际格子、正常宿主和守护复验合计驻留与恢复。当前本机保留真实桌面文件、图标注册表偏好和可见状态。
- [ ] 2.8 实机操作 Explorer 空白处物理双击，并验证两块不同 DPI 屏幕间的拖动和显示切换。当前仅单屏，输入桌面无法提供该组实测。可见回归覆盖托盘触发的原生格子隐藏和恢复。

## 4. M3 入站 OLE 后的同口径对照

- [ ] 2.9 `b07f5d2` 上启用映射格入站后，原组合脚本三轮为 22,081,536 / 21,950,464 / 21,954,560 B。当前功能组合超出 20 MB；早前 2.6 数值保留为历史实测，需在保留 `RegisterDragDrop` 的条件下复验。[入站验证及驻留对照](../2026-12-04-drop-files-into-mapped-fences/tasks.md)
