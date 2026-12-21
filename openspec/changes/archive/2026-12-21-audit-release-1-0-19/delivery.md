# 1.0.19 交付清单
提交 test(release): cross-check 1.0.19 milestone evidence and portable residency

## 正式产物

75d7707 到 fd034fd 的 src 和 scripts 无差异。主仓库分别运行 python -B openspec/changes/archive/2026-12-21-audit-release-1-0-19/verify.py publish 和 [安装态复核](../2026-12-21-verify-release-75d7707/verify.py) 加 publish，均退出 0。下列同包实测使用 1.0.19，历史子案记录未重新执行的交互。此清单不等同于所有需求均通过。

## PRD §8

- M1。Program.cs 正常路径先检查冲突，再创建 MountedDesktop、托盘及图标恢复。历史 [1.2～1.9](../2026-12-04-m1-desktop-host-foundation/tasks.md) 覆盖路径、同会话互斥唤醒、四类冲突替身、层级和守护。现场 [显示通知](../2026-12-04-handle-display-changes/tasks.md) 为 2560×1440、96 DPI。[真实 Edge 前台及 Win+D](../2026-12-04-restore-mounted-fence-hit-testing/delivery.md) 是来宾 Progman。1.0.19 实装六轮检查原生图标隐藏和恢复，四次正常两次强杀。未以显示通知代替人工锁屏和热插拔。
- M2。FenceSession、FenceMenu 和 DesktopFenceWindow 负责目录、映射、视图排序、位置及交互。[2.1～2.5](../2026-12-04-deliver-fence-engine/tasks.md) 含目录枚举、分辨率布局、网格列表、创建、八向缩放、吸附、锁定、折叠、贴边、标签合并与拆分。[实际空白双击](../2026-12-04-toggle-widgets-with-desktop/tasks.md) 已有 22621 单屏记录。旧案 2.8 双屏部分仍缺，2.9 及两个旧子案的 20 MB 按现行 §8 作为优化目标，未达到。
- M3。Program.cs 接通 Organize、UndoOrganization、ApplyRules 和 DesktopMenuMailbox。DesktopMenuActions.cs 有八个动词。[原生右键与 OLE](../2026-12-04-deliver-shell-integration/tasks.md) 历史见 360 压缩扩展、CF_HDROP 和取消，Edge 收到真实文件字节，另有 [Explorer 菜单](../2026-12-04-fix-explorer-desktop-menu-cascade/tasks.md) 和 [映射拖入](../2026-12-04-verify-explorer-drop-into-fence/delivery.md)。1.0.19 同包验证压缩、音视频预置、取消及 CLI 归类。未复跑所有第三方程序。
- M4。正常入口创建 NoteSession、TodoPanelSession、CalendarPanel 和 WidgetLiveSync。见 [父案](../../2026-12-04-deliver-widget-suite/tasks.md) 的便签格式、图像、列表、提醒、月历及同步。历史 [双便签拼音和粘贴](../2026-12-04-verify-normal-note-ime-window/tasks.md) 覆盖旧焦点失败后的实际方案，早期失败原型没有采用。[PNG 拖入](../2026-12-04-verify-note-explorer-drop/tasks.md) 为 22621 单屏。22631 上 python -B tests/smoke/note-layer.py --package <解压目录> 退出 0，验证无参入口、Explorer 层级、置顶、内容、透明度和重启。旧固定层级断言由 a19045c 依据真实图标状态更新。1.0.19 另验真实便携接收端实时更新和四类提醒。4.6 的副屏固定与混合 DPI 未实测。
- M5。托盘 ConfigureSearch 和 OpenSettings 接入正常入口。[热键修改](../2026-12-04-configure-search-hotkey/tasks.md)、[登录启动](../2026-12-04-configure-login-startup/tasks.md) 使用实际注册检查和临时注册表蜂巢，未执行注销。[1.0.18 六组检索](../2026-12-21-verify-mounted-everything/delivery.md) 区分真实入口和隔离预览。1.0.19 复验真实 Everything 和热键消息，未全局发送按键。[安装升级及四窗](../2026-12-21-verify-release-75d7707/delivery.md) 为 23,941,120～24,256,512 B、242.59～355.55 ms，72 项像素最高 165.3011 ms，覆盖历史超限版本之后的新版场景。

## 同包单格

Windows 22631 执行 python -B tests/smoke/minimal-fence-residency.py --scope host --app <解包 EXE> --cli <同包 CLI> --default-only --measure-refresh --rounds 3 --output host.jsonl，退出 0。[记录](host.jsonl) 中四个运行文件哈希与 ZIP 一致。使用 --measure-mounted-host 安全挂载，不切换用户图标偏好，非实装图标接管。Progman、12 文件、5 秒合计工作集 21,217,280 / 21,372,928 / 21,168,128 B。首次可用 200.59 / 200.24 / 200.75 ms。像素最慢 188.9517 / 194.7367 / 192.7091 ms。正常、强杀、正常，守护均退出 0。旧 206.0849 ms 单次超线未归因。

## 后续

PRD §7 要求缩略图缓存有固定容量 LRU。当前 FenceIconCache.Use 只保留视口内条目，移出即删除。需单独核对滚动复用、文件变更失效、句柄及内存约束。24H2+、混合 DPI、锁屏和插拔依用户要求保留为环境边界。
