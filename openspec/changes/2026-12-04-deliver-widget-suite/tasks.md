# M4 轻办公验收

首次审计基线 `2818b20`。目前原生窗口与产物证据主要覆盖 Windows 11 企业版 22631、win-x64、.NET SDK 11.0.100。

## 1. 图片便签

- [x] 4.1 [本地存储](../archive/2026-12-04-persist-desktop-notes/tasks.md)与[独立原生便签](../archive/2026-12-04-show-desktop-notes/tasks.md)。验证多窗口、正文保存、独立位置、关闭前保存、重启恢复和可访问名称。
- [x] 4.2 [WIC 降采样与放大视图](../archive/2026-12-04-show-desktop-notes/tasks.md)、[图片拖入](../archive/2026-12-04-drop-note-images/tasks.md)与[原图另存](../archive/2026-12-04-save-note-original/tasks.md)。验证隔离 PNG/DIB 经真实 `WM_PASTE`、实际绘制像素、原图字节和恢复。
- [x] 4.3 [标题栏六色切换](../archive/2026-12-04-switch-note-colors/tasks.md)、[便签回收与恢复](../archive/2026-12-04-restore-deleted-notes/tasks.md)及[历史便签快捷搜索入口](../archive/2026-12-04-build-quick-search/tasks.md)。
- [x] 4.4 [Markdown 行内加粗、斜体和删除线](../archive/2026-12-04-format-note-markdown/tasks.md)，验证真实系统菜单、中文选区、撤销、光标与重启读回。
- [x] [无序/有序列表与内联勾选清单](../archive/2026-12-04-edit-note-lists/tasks.md)、[Markdown 导出](../archive/2026-12-04-export-note-markdown/tasks.md)已分案验证。
- [x] [便签预览直接切换清单](../archive/2026-12-04-toggle-note-preview-checklist/delivery.md)，验证正常托盘入口、来宾真实输入、长行滚动、原生撤销和重启。
- [x] 4.20 [轻量 Markdown 正文预览](../archive/2026-12-04-render-note-markdown/tasks.md)与[单张便签正文字号](../archive/2026-12-04-adjust-note-font-size/tasks.md)，验证粗体、斜体、删除线、列表、清单、字号、滚动与原生可访问文本。
- [x] 4.22 [便签选区文字颜色](../archive/2026-12-04-color-note-text/tasks.md)，验证主题对应色、更换、清除、撤销、导出和重启。
- [x] 4.23 [便签选区高亮](../archive/2026-12-04-highlight-note-text/tasks.md)，验证折行和滚动、与文字颜色组合、撤销、导出和重启。
- [x] 4.5 [便签独立透明度](../archive/2026-12-04-adjust-note-opacity/tasks.md)、[标题条与贴边自动隐藏](../archive/2026-12-04-roll-up-desktop-notes/tasks.md)、[便签桌面嵌入和置顶](../archive/2026-12-04-switch-note-layer/tasks.md)及[选屏](../archive/2026-12-04-pin-note-to-monitor/tasks.md)。已验证独立窗口属性、重启、真实 Explorer 父层和图标层顺序、当前屏选择及离线屏回退。
- [x] 4.6 [隔离桌面的真实截图剪贴板](../archive/2026-12-04-preserve-note-screenshot-colors/tasks.md)。Windows Sandbox 来宾 22H2 用正常便携宿主、独立置顶便签和来宾 Ctrl+V，读回全部 14,400 个 RGB 像素。
- [x] 4.6 [Explorer 拖入、固定及 Win+D](../archive/2026-12-04-verify-note-explorer-drop/tasks.md)。Windows Sandbox 22621.3296 单屏的正常宿主中，SendInput 拖入独立置顶便签，验证源 PNG 与附件字节一致。固定本屏和缩略图随重启恢复，嵌入桌面层的便签经两次真实 Win+D 显示并恢复原遮挡。
- [x] 4.6 [原生拼音和编辑层恢复](../archive/2026-12-04-verify-normal-note-ime-window/tasks.md)。真实 MSI 的两张便签各自提交拼音，普通顶层时仍保持原便签和 EDIT HWND。外部焦点和两次 Win+D 恢复嵌入，置顶偏好保持原值，图片与两张便签编辑随重启恢复。
- [ ] 4.6 实机联调。在支持的 Win11 24H2+ 双屏交互桌面复验真实截图粘贴、拖入独立窗口、固定副屏并重启，核对原图、位置、跨 DPI 和 Win+D。

## 2. 桌面待办

- [x] 4.7 [快速回车新增、勾选/恢复和完成项沉底](../archive/2026-12-04-show-desktop-todos/tasks.md)及[全部、今日、已完成和自建清单](../archive/2026-12-04-organize-todo-lists/tasks.md)。
- [x] 4.8 [正文、优先级和截止时间](../archive/2026-12-04-edit-todo-details/tasks.md)、[每天/工作日/每周](../archive/2026-12-04-repeat-todo-tasks/tasks.md)及[每月重复](../archive/2026-12-04-repeat-todos-monthly/tasks.md)。
- [x] 4.9 [到期弹窗和 Shell 通知](../archive/2026-12-04-remind-due-todos/tasks.md)。已验证托盘时钟、实际弹窗、Shell 接受、完成排除、改期通知、重启去重和日程回归。
- [x] 4.10 [设置中心配置待办完成项自动折叠](../archive/2026-12-04-fold-completed-todos/tasks.md)，保留展开、已完成筛选、恢复及搜索定位入口。
- [x] 4.24 [待办的桌面嵌入、置顶与选屏](../archive/2026-12-04-place-desktop-todo/tasks.md)，在正常宿主验证父层、图标层顺序、置顶、离线屏回退和重启。

## 3. 桌面月历和轻办公设置

- [x] 4.11 [原生月历](../archive/2026-12-04-show-desktop-calendar/tasks.md)、[二十四节气](../archive/2026-12-04-show-calendar-solar-terms/tasks.md)、[放假与调休标记](../archive/2026-12-04-mark-calendar-holidays/tasks.md)和[农历及节假日设置](../archive/2026-12-04-configure-calendar-display/tasks.md)。
- [x] 4.12 [日程新建](../archive/2026-12-04-create-calendar-event/tasks.md)、[跨月重复](../archive/2026-12-04-expand-calendar-recurrence/tasks.md)、[后台定时提醒](../archive/2026-12-04-deliver-calendar-reminders/tasks.md)和[底部近期日程及待办预览](../archive/2026-12-04-preview-upcoming-calendar-items/tasks.md)。
- [x] 4.25 [月历的桌面嵌入、置顶与选屏](../archive/2026-12-04-place-desktop-calendar/tasks.md)，已验证原生父层与置顶、现有月历操作、离线屏回退和重启。
- [x] 4.13 [选择同步目录、SQLite/原图一致快照、版本冲突保留](../archive/2026-12-04-sync-widget-snapshots/tasks.md)及[后台监听](../archive/2026-12-04-watch-widget-sync-directory/tasks.md)。
- [x] 4.14 [新建便签默认配色与字号](../archive/2026-12-04-configure-note-defaults/tasks.md)，验证即时新建、旧便签独立、实际渲染和重启读回。
- [x] 4.21 [配置待办和日程的提醒提示音](../archive/2026-12-04-configure-widget-reminder-sound/tasks.md)，已通过原生弹窗、Shell 通知接收、即时应用及重启读回。
- [x] 4.15 [运行中的轻办公窗口应用无冲突入站快照](../archive/2026-12-04-apply-widget-sync-live/tasks.md)。真实便携宿主用两个隔离资料目录验证文件到达、四窗刷新、草稿保留和 SQLite 并发访问。
- [x] 4.15 [Syncthing 双端实机联调](../archive/2026-12-04-verify-widget-sync-two-peers/tasks.md)。隔离主机和 Windows Sandbox 各自运行正常产品，经实际 TCP 双向传送快照。专用 TCP 路径中断后，恢复连接触发来宾原进程自动入站。
- [x] 4.16 [月历倒数日或纪念日](../archive/2026-12-04-show-calendar-milestone/tasks.md)，验证正常入口、日期距离、按年重复、清除和重启。

## 4. 稳定性与正式验收

- [x] 4.17 已取得双 Native AOT 与原生窗口回归证据，月历和同步监听在 `c0dd1f2` 发布后复跑通过。单独的 SQLite 数据目录、便携数据与发布使用记录可见对应子案。
- [x] 4.18 [轻办公窗口驻留诊断](../archive/2026-12-04-measure-widget-residency/tasks.md)在 `4ed91f0` 的空格布局便携宿主中观察到关闭窗口后 18,644,992–21,823,488 B，独立快捷搜索预览关闭后 18,444,288 B。
- [x] 4.19 [1.0.21 安装与升级](../archive/2026-12-21-verify-release-7026d0e/delivery.md)。六轮最高 24,338,432 B、362.44 ms，升级后 24,391,680 B，正常和强杀恢复通过。
  - [1.0.20 安装与升级](../archive/2026-12-21-verify-release-65af04c/delivery.md)。六轮最高 24,821,760 B、435.80 ms，升级后 24,973,312 B，正常和强杀恢复通过。
  - [1.0.19 安装与升级](../archive/2026-12-21-verify-release-75d7707/delivery.md)。六轮最高 24,256,512 B、355.55 ms，正常和强杀恢复通过。
  - [1.0.18 安装与升级](../archive/2026-12-21-verify-release-28cf5e1/delivery.md)。六轮最高 24,969,216 B、370.53 ms，正常和强杀恢复通过。
  - [1.0.17 正式发布基线逐轮复核](../archive/2026-12-21-verify-installed-release-budget/delivery.md)。22621 安装态六轮四窗合计 24,084,480～24,461,312 B，冷启动 239.06～346.43 ms，正常及强杀恢复 59.73～98.04 ms。未覆盖 24H2+ 和混合 DPI 双屏。
  - 历史对照。[挂载组合隔离实测](../archive/2026-12-04-measure-m5-mounted-host/tasks.md)在含搜索绘图优化的基线三轮可用 298～303 ms，关闭五窗后静置 36.76～36.88 MB，非空四窗可见且搜设已关闭时静置 48.59～49.43 MB。样本含真实 Explorer 挂载、可见文件格及长期驻留守护，保护原生图标偏好。
  - 复测 a19045c（Win11 22631，隔离目录，真实 Explorer 挂载，win-x64 Native AOT）。运行 mounted-host-performance.py --check-thresholds --rounds 3 --settle 3，三轮按顺序观察到宿主可用 315.42 / 312.44 / 309.06 ms，文件及目录增删的像素更新上界各轮最大 189.30 / 176.63 / 187.60 ms。四窗可见时宿主与守护合计 35,659,776 / 35,397,632 / 35,319,808 B，三轮均超 25 MB，命令退出 1。退出方式依次为正常、正常、强杀。
  - [正式 MSI 安装态 f5b3f6e](../archive/2026-12-04-measure-installed-desktop-host/delivery.md#f5b3f6e-同口径复测)在 Windows Sandbox 22621 独立验收启动、非空四窗工作集、动态刷新和两种真实恢复。四窗 25 MB 项保持开放。
  - [正式 MSI 安装态 a54ed82](../archive/2026-12-04-measure-installed-desktop-host/delivery.md#a54ed82-发布-msi-复测)完成三轮启动、四窗、增删和两种实际图标恢复。四窗 25 MB 项保持开放。

- [图片便签安装态重开回归](../archive/2026-12-04-verify-reopened-image-release/delivery.md)在 c8a3ffa 的正式 MSI 上六轮四窗仍超 25 MB，正常及强杀恢复通过，最终已保存图片重启可用 287.03 ms。4.19 继续开放。
  - [258c218 正式 MSI 与便携包复测](../archive/2026-12-05-verify-release-258c218/delivery.md)在 Windows Sandbox 22621 安装态六轮测得文本四窗 25,706,496～26,247,168 B，图片四窗 26,550,272～27,000,832 B。宿主可用 231.44～340.35 ms，正常退出与强杀恢复通过。22631 便携包按另一开窗顺序测得 31,100,928 和 31,621,120 B。4.19 仍未通过。
  - [1.0.10 正式 MSI 与便携包复测](../archive/2026-12-05-verify-release-b158295/delivery.md)在 `b158295` 的 Windows Sandbox 22621 安装态六轮四窗为 25,645,056～27,074,560 B，均超 25 MB。冷进程可用 236.82～361.36 ms，真实刷新、正常及强杀恢复、PNG 原图持久化及图片重开通过，重开可用 280.52 ms。4.19 继续开放。
  - [e746328 正式 MSI 1.0.11 分阶段页归因](../archive/2026-12-05-attribute-current-installed-m5/delivery.md)在 Windows Sandbox 22621 正式安装态实测文本四窗 26,394,624～26,497,024 B，图片四窗 26,669,056～27,009,024 B。宿主可用 234.74～392.74 ms，正常退出和强杀恢复通过。工作集采于便签像素读回之前，4.19 保持开放。
  - [1fc086d 正式 MSI 1.0.13 实装与升级](../archive/2026-12-05-verify-release-1fc086d/delivery.md)在 Windows Sandbox 22621 测得文本四窗 25,563,136～26,226,688 B、图片四窗 26,030,080～26,456,064 B。六轮首次可用 221.92～375.63 ms，最慢刷新 135.75 ms，正常及强杀图标恢复通过。1.0.12 原位升级资料保留通过，4.19 保持开放。
  - [1.0.12 正式 MSI 与便携包复测](../archive/2026-12-05-verify-release-ded1a31/delivery.md)在 `ded1a31` 的 Windows Sandbox 22621 正式安装态六轮四窗为 26,075,136～26,988,544 B，均超 25 MB。首次可用 224.11～362.06 ms，最慢真实像素刷新 136.3544 ms，正常及强杀恢复通过，PNG 按原字节保存且重开可用 274.39 ms。4.19 继续开放。
  - [异步便签图片的正式 MSI](../archive/2026-12-05-evaluate-async-note-image-decode/delivery.md)默认在后台解码且保持窗口响应，诊断对照四窗减少 806,912／344,064 B。22621 正式安装两轮四窗为 26,042,368～26,537,984 B，宿主可用 257.32～369.70 ms，最慢实际文件格像素刷新 135.9177 ms，正常退出和强杀均恢复。4.19 继续开放。
  - [同源原生 SQLite 对照](../archive/2026-12-05-evaluate-native-sqlite-size/delivery.md)用 1.0.13 相同 App、CLI、守护比较 NuGet 和资源一致的 CFG /O1，两对 SQLite 均少 307,200 B，候选四窗 25,645,056 和 26,087,424 B。保留 NuGet 依赖及 4.19 开放。
  - [工作站 GC 并发对照](../archive/2026-12-05-evaluate-workstation-gc-concurrency/delivery.md)用同一实装包开关后台 GC，普通四窗一降一升，关闭并发后的两组大库静置均增长。保留首次候选冷启动 657.29 ms 失败，维持默认模式与 4.19 开放。
  - [1.0.14 实装与升级](../archive/2026-12-21-verify-release-86127af/delivery.md) 六轮四窗 25,235,456～25,837,568 B，冷启动 250.53～348.08 ms，最慢像素 135.8772 ms。恢复与格外图标通过，4.19 仍开放。
  - [1.0.15 实装与升级](../archive/2026-12-21-verify-release-e2d938c/delivery.md) 六轮四窗 25,227,264～25,632,768 B，冷启动 276.03～443.90 ms，最慢像素 195.1261 ms，图片重开与恢复通过。4.19 仍开放。
  - [1.0.16 全新安装与升级](../archive/2026-12-21-verify-release-516a073/delivery.md) 四轮超线，最高 25,403,392 B。
  - [1.0.17 发布训练与实装](../archive/2026-12-21-build-profiled-sqlite/delivery.md) 六轮 24,084,480～24,461,312 B，冷启动 239.06～346.43 ms。升级后 24,633,344 B。正常和强杀恢复通过。22631 安全挂载另有一次文件夹刷新超线，须在最终基线复核。
