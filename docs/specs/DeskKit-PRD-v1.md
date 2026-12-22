#  **DeskKit（桌匣）项目需求与技术规格书**

**产品定位**：极致轻量的 Windows 桌面整理与轻办公工具箱——完整复刻原版「WPS 桌面助手」的所有核心功能，剥离账号绑定与冗余后台服务，全程面向 AI Agent 自动化开发与迭代设计。

* **仓库简介（EN）**：Ultra-lightweight Windows desktop organizer & productivity toolkit (fences, folder mapping, image sticky notes, to-do, calendar, instant search).  
* **仓库简介（ZH）**：极致轻量的 Windows 桌面整理与轻办公工具箱——分区格子、磁盘映射、图片便签、待办日历与极速搜索。

# **1\. 工程命名与目录规范**

为避免 AI Agent 在自动化编码过程中出现命名发散，全局强制执行以下规范：

| 规范项 | 标准值 | 说明 |
| :---- | :---- | :---- |
| 产品名称 | DeskKit / 桌匣 | 窗口标题、托盘提示、安装包名称 |
| GitHub 仓库名 | DeskKit | 统一项目标识 |
| 主进程 / 可执行文件 | DeskKit.exe | 任务管理器、开机自启项统一标识 |
| 单实例互斥锁（Mutex） | Global\\DeskKit\_SingleInstance | 防止重复启动导致多进程争抢桌面图标 |
| 配置与数据目录 | %APPDATA%\\DeskKit\\ | 存放 layout.json、rules.json、deskkit.db；若程序根目录存在 portable.flag，则自动切换至 ./data/ 进入便携模式 |
| 日志与缓存目录 | %LOCALAPPDATA%\\DeskKit\\ | 存放缩略图缓存与崩溃日志，与用户数据隔离（便携模式下切换至 ./cache/） |
| 代码模块化命名 | C\#：DeskKit.Core / DeskKit.Host / DeskKit.Shell / DeskKit.Widgets；Rust：deskkit-core / deskkit-host / deskkit-shell / deskkit-widgets | 严格对应分层架构 |
| 调试与测试 CLI（可选） | deskkit-cli | 供 AI Agent 自动化冒烟测试（查询格子坐标、触发一键整理、读取状态等） |

# **2\. 项目目标与硬性架构约束**

* **极致低内存**：全功能常驻静置内存控制在 5 \~ 25 MB 以内，冷启动时间 \< 500 ms。  
* **禁止重型前端框架**：严禁使用 Electron、CEF 或常驻 WebView2 作为桌面格子或轻办公组件的渲染层。  
* **非侵入式接管**：严禁向 explorer.exe 注入 DLL 或 Hook SysListView32（防止杀毒软件误报及 Windows 更新引发崩溃）。采用隐藏原生桌面图标 \+ 自研底层无边框窗口接管方案，且程序正常退出或异常崩溃后必须自动恢复原生桌面图标。  
* **本地优先（Local-First）与便携模式**：便签、待办、日历与布局配置全部本地持久化（SQLite / JSON / Markdown），不依赖中心化账号系统；支持 portable.flag 便携模式，并预留自定义同步目录 / WebDAV 扩展口。  
* **分层解耦**：严格拆分核心业务/规则引擎与薄 Win32/Direct2D 渲染层，便于 AI Agent 编写单元测试与分阶段验收。

# **3\. WPS 桌面助手全维度调研基线与 DeskKit 完整功能/样式规格**

## **3.1 原版调研基线与痛点修正原则**

* **调研锚点**：对标原版金山 WPS 桌面助手（内部入口 `/kdesktop /StartFrom=desktop_shortcut`，常见提取版 `v12.1.0.16929`，已于 2024 年 11 月 21 日停更；关联的 WPS 便签亦已公告将于 2027 年 12 月 31 日停服）。  
* **去芜存菁原则**：  
  * **1\. 剥离捆绑与强制入口**：原版首次整理会自动创建“网盘”格子，且便签/同步强绑定 WPS 账号导致绿色提取版便签不可用；DeskKit 彻底去除强制网盘格子与账号登录，全部数据本地优先。  
  * **2\. 补齐原版高频痛点**：针对原版社区长期反馈的痛点——便签编辑能力过弱（无字号/颜色/列表编号/贴边隐藏）、便签深色模式适配差、版本升级丢失格子布局与图标大小设置、新版 64 位系统操作桌面文件易崩溃、与同类软件并发冲突——在 DeskKit 中作为一等需求直接解决。  
  * **3\. 样式透明标注**：原版已停更且无公开 UI Design Token；下文「视觉样式与配色规范」在还原原版清爽、低干扰、半透明毛玻璃气质的基础上，补充了精确可落地的像素尺寸与明暗双主题色值，供 AI Agent 在 Direct2D 中零歧义实现。

## **3.2 核心模块一：桌面格子（分区收纳）与文件夹映射**

* **一键智能整理与自动归类**：  
  * 首次整理按默认规则将桌面文件、文件夹与快捷方式自动分流至标准格子：**文档、文件夹、图片、软件/应用、其他**（不强制生成网盘格子）。  
  * **新文件自动归类**：可在设置中开关；新保存/下载到桌面的文件在防抖后按 `rules.json` 优先级自动进入目标格子。  
  * **自定义整理规则**：支持按文件扩展名、通配符、文件名关键词、是否为目录进行匹配；原生预置覆盖常见办公文档、设计稿（PSD/AI/Sketch/Axure `.rp`）、代码工程、压缩包、音视频等规则，并支持配置“排除列表”（如指定快捷方式留在格外观）。  
* **格子生命周期与空间管理**：  
  * **基础操作**：新建格子、双击标题栏或右键重命名、八方向拖拽缩放、窗口边缘与网格磁吸对齐、锁定格子（禁止误拖动与误缩放）、解散当前格子（图标安全释放回桌面或默认收纳格）、一键撤销整理/恢复系统原生桌面。  
  * **多格子叠加（标签页化 / Tabs）**：将一个格子拖到另一个格子标题栏上合并为多标签格子，顶部 Tab 栏快速切换，也可将单个 Tab 拖出独立成格。  
  * **自动折叠（卷帘收起）**：支持双击标题栏或点击按钮手动收起仅留标题栏；支持开启“鼠标移出自动折叠、悬停自动展开”（可配延迟毫秒数）。  
  * **贴边自动隐藏**：格子贴靠屏幕顶部/左侧/右侧边缘时自动隐藏为半透明细条，鼠标触边平滑滑出；支持按单格子开关。  
* **格子内文件浏览、视图与排序**：  
  * **视图模式**：图标网格视图（默认）与紧凑列表视图切换；列表显示修改日期及时间，相邻同日期项目共享日期标记；普通桌面格支持全部、文档、文件夹、图片、其他无磁盘移动筛选；支持自定义图标大小（小 24px / 中 32px / 大 48px / 超大 64px）与网格间距。
  * **排序方式**：按名称、修改时间、文件类型、文件大小（升序/降序），以及手动拖拽自由排序。  
  * **溢出滚动**：格子内文件超出可视区时支持滚轮平滑滚动，隐藏式细滚动条悬停显现。  
  * **布局跨版本持久化**：完整保存每个显示器的格子坐标、尺寸、Tab 组合、图标大小、排序方式、透明度与配色覆盖，升级软件绝不丢失布局。  
* **文件夹映射（磁盘映射 / Live Folders）**：  
  * 将任意磁盘路径（如 `D:\Projects`、`E:\素材库`）直接映射为桌面独立格子，不复制、不移动原文件，不占用 C 盘空间。  
  * 格子标题栏显示小型“映射链接”角标以区分普通桌面格子；内部支持实时目录变更监听、双击打开、子文件夹进入与返回上一级（面包屑/返回按钮）、拖拽移入/移出、原生右键菜单。  
  * 格内搜索：支持当前映射目录按文件名筛选，打开子目录时清除筛选，并可用 Ctrl+F 或标题搜索按钮打开。
  * 快捷操作：支持“打开原文件夹所在位置”、“更改映射路径”与“取消映射（安全提示：仅移除桌面映射格子，绝不删除磁盘原文件）”。

## **3.3 核心模块二：桌面交互增强、右键菜单与全局快捷搜索面板**

* **桌面交互与防冲突机制**：  
  * **双击桌面空白处**：一键隐藏或恢复所有桌面图标与格子（支持在设置中开关，可选是否同时隐藏轻办公组件）。  
  * **多显示器与分辨率适配**：各屏幕独立维护格子布局与 Per-Monitor DPI V2 缩放；拔插副屏或游戏切分辨率后自动回退并记忆各分辨率组合的快照。  
  * **同类软件冲突检测**：启动时检测常见桌面整理进程（如腾讯桌面整理、酷呆桌面、原版 WPS `kdesktop`、Fences），发现冲突时弹窗提醒避免互相抢占 `SysListView32`。  
* **全局快捷搜索与桌面面板（默认快捷键 Alt+X）**：  
  * 还原原版 `Alt+X` 一键呼出悬浮桌面面板/快速搜索的高频体验，可替代系统 Win 键搜索，支持自定义快捷键。  
  * **检索范围与分组**：全部结果、**最近使用文档**（整合系统 Recent 目录与常用办公文档记录，实现原版 WPS 办公助手最常用的“最近文档速开”）、本地文件/文件夹、已安装程序快捷方式。  
  * **检索引擎策略**：优先无缝对接本机 Everything IPC 实现全盘毫秒级搜索；未安装 Everything 时自动无缝降级为低优先级后台增量索引 \+ SQLite FTS5，且免管理员提权即可用。  
  * **全键盘流操作**：`↑`/`↓` 切换、`Tab` 切换分类标签、`Enter` 直接打开、`Ctrl+Enter` 打开文件所在目录、`Ctrl+C` 复制路径、`Esc` 或失焦自动收起并释放 UI 渲染缓存。  
* **三级右键菜单完整定义**：  
  * **桌面空白处右键**：集成可开关的 DeskKit 菜单组——「一键整理桌面」、「新建格子」、「映射文件夹到桌面」、「新建桌面便签」、「隐藏或显示桌面格子」、「呼出快捷搜索（Alt+X）」、「DeskKit 设置中心」、「退出并恢复原生桌面」。
  * **格子标题栏或格内空白右键**：「重命名格子」、「新建标签页（或映射目录）」、「视图与图标大小（图标/列表；小/中/大）」、「排序方式（名称/时间/类型/大小）」、「自动折叠」、「贴边自动隐藏」、「锁定格子位置与大小」、「格子外观与透明度」、「解散当前格子 / 取消映射」。
  * **格子内文件右键**：100% 透传 Windows 原生 `IContextMenu` / `IContextMenu3`（完整保留解压软件、Git、发送至、属性等所有第三方 Shell 扩展），并支持跨应用标准 OLE (`CF_HDROP`）拖拽。

## **3.4 核心模块三：桌面轻办公组件（便签 / 待办 / 日历）**

所有轻办公组件复用底层桌面宿主窗口引擎，支持「嵌入桌面层（免疫 `Win+D`）」与「窗口置顶（Always on Top）」两种层级切换，支持绑定固定至指定副屏。

* **桌面便签（Sticky Notes）—— 复刻并重点补齐原版短板**：  
  * **编辑能力增强**：支持纯文本与轻量富文本/Markdown，补齐原版缺失的**字号调节、文字颜色/高亮、加粗/斜体/删除线、无序项目符号、有序编号列表、内联勾选清单（Checklist）**。  
  * **直接贴图**：支持 `Ctrl+V` 从剪贴板直接粘贴截图或拖入本地图片，磁盘原图保存于数据目录 `images/`，渲染时经 WIC 按显示尺寸降采样防止内存暴涨；点击图片支持灯箱查看大图或另存为。  
  * **窗口交互**：支持多张便签独立存在、顶部标题栏一键切换便签配色、独立透明度调节、收起为标题条、**贴边自动隐藏**（解决原版痛点）、快速搜索历史便签与回收站防误删。  
  * **数据存储**：本地 SQLite（`deskkit.db`）+ 可选导出 Markdown，支持指定同步文件夹（配合 OneDrive/坚果云/Syncthing 实现无账号多端同步）。  
* **桌面待办（To-Do）**：  
  * 支持快速单行回车新建任务、一键勾选划掉（已完成项可折叠归档或自动沉底）、清单分类筛选（今日 / 全部 / 已完成 / 自定义分类）。  
  * 支持任务**优先级色标**（普通 / 中 / 高）、截止日期与定时弹窗/系统 Toast 提醒、基础周期重复（每天/工作日/每周/每月）。  
* **桌面日历与日程（Calendar）**：  
  * 紧凑型桌面月历卡片，内置**农历日期、二十四节气、中国法定节假日“休”与调休“班”角标**、今日高亮环。  
  * 双击日期快速新建日程：支持标题、起止时间、提醒方式（桌面弹窗 / Windows 通知）与提前量、重复规则、颜色分类标签（工作/个人/会议/重要）。  
  * 底部折叠区显示“近期日程 / 待办预览”，可选开启“倒数日/纪念日”轻量卡片。

## **3.5 设置中心完整结构（按需加载，关闭即销毁以保低内存）**

设置窗口不常驻内存，仅在用户点击托盘或右键打开时创建，关闭后立即销毁释放资源，设有常用、桌面整理、快捷搜索、关于 4 个顶层页面，外观与格子、轻办公组件从常用页进入：

* **常用**：开机自启动、便携模式状态与数据目录查看/打开、双击桌面空白隐藏图标开关、桌面右键菜单集成开关、同类整理软件冲突检测开关、布局与规则一键导出/导入备份、一键恢复系统原生桌面。
  * **外观与格子**：主题模式（浅色 / 深色 / 跟随系统）、材质切换（毛玻璃亚克力 / 半透明纯色）、全局格子透明度滑块（0%\~100%）、默认格子配色方案、圆角大小、字体与字号、全局图标大小、自动折叠延迟、贴边隐藏触发灵敏度。
  * **轻办公组件**：默认便签配色与字体、待办完成自动折叠、日历显示农历与节假日/调休开关、提醒提示音开关、自定义本地同步目录配置。
* **桌面整理**：启用新文件自动归类总开关、可视化规则列表（拖拽调整优先级）、按扩展名/通配符/关键词增删改规则、忽略排除清单管理。
* **快捷搜索**：全局搜索面板快捷键（默认 `Alt+X`）、隐藏或显示桌面格子快捷键、新建便签快捷键、Everything IPC 优先联动开关、本地降级索引目录范围与手动重建索引按钮。
* **关于**：显示产品版本与本地使用说明。

## **3.6 视觉样式、排版与明暗双主题配色规范（Design System Tokens）**

所有视觉元素由 Direct2D / DirectWrite 硬件加速绘制，严格遵守 Per-Monitor DPI V2 缩放（下列像素基准为 96 DPI / 100% 缩放）。

### **1\. 排版与几何尺寸基线**

* **字体族**：优先 `Segoe UI Variable`（英文/数字）+ `Microsoft YaHei UI`（中文），回退 `Microsoft YaHei`。  
* **字号层级**：格子标题 `13px SemiBold`；Tab 标签 `12px Medium`；文件图标名称 `12px Regular`（最多显示 2 行，超出省略号，选中态展开完整名称，附带柔和文字投影保障复杂壁纸可读性）；便签正文默认 `14px Regular`（支持 `12~20px` 调节）；搜索框输入 `16px Regular`。  
* **几何与间距**：  
  * 格子桌面风格外框圆角：`0px`（旧明暗主题 `8px`，可覆盖）；内部文件选中/悬停底块圆角：`6px`；外框描边：`1px` 半透明高光边框。
  * 格子标题栏高度：`32px`（左右内边距 `10px`，悬停时平滑淡入右侧折叠、锁定、视图、更多及映射搜索图标；键盘聚焦显现，默认静置弱化视觉干扰）。
  * 普通桌面格分类栏：`28px`，选中项下划线和可访问名称标记。格子内边距：`8px`；图标单元默认网格尺寸：`76×84px`（中图标 `32×32px`）。新格子以工作区右上为锚点，默认 `280×418 DIP`，顶部预留 `24 DIP`，格间 `4 DIP`；与已显示组件避让，向下、向左排列并按可用空间缩小。已有存储位置保持。
  * 贴边隐藏暴露细条宽度：`4px`（悬停 `120ms` 后平滑展开）。  
  * 全局搜索面板（`Alt+X`）：居中悬浮圆角卡片，宽 `640px`、空查询单行高 `48px`，输入或打开最近列表时固定顶边向下展开，最大高 `460px`、圆角 `12px`，附带柔和多层阴影。

### **2\. 桌面格子明暗双主题与预设色板（RGBA / Hex）**

| 预设名称 | 适用模式 | 格子主体底色（默认透明度） | 标题栏底色 | 1px 边框色 | 主文字 / 选中高亮色 |
| :---- | :---- | :---- | :---- | :---- | :---- |
| **极夜曜黑（传统深色）** | 深色 | \#181A1F（Alpha 62% \+ 毛玻璃） | \#101216（Alpha 74%） | rgba(255,255,255,0.12) | \#F3F4F6 / rgba(59,130,246,0.32) |
| **经典雾白（传统浅色）** | 浅色 | \#F7F9FC（Alpha 70% \+ 毛玻璃） | \#FFFFFF（Alpha 82%） | rgba(15,23,42,0.10) | \#1F2937 / rgba(37,99,235,0.16) |
| **晴空浅蓝** | 浅/深通用 | \#EBF5FF（浅 72%）/ \#16263A（深 66%） | 略深 8% | 主题半透明边 | 自适应深/浅 / \#3B82F6 (28%) |
| **鼠尾草绿** | 浅/深通用 | \#ECFDF5（浅 72%）/ \#152A22（深 66%） | 略深 8% | 主题半透明边 | 自适应深/浅 / \#10B981 (28%) |
| **暖沙米灰** | 浅/深通用 | \#FBF8F3（浅 74%）/ \#28241E（深 66%） | 略深 8% | 主题半透明边 | 自适应深/浅 / \#D97706 (24%) |
| **静谧靛蓝** | 深色优选 | \#1E2235（Alpha 66% \+ 毛玻璃） | \#151828（Alpha 78%） | rgba(165,180,252,0.16) | \#EEF2FF / rgba(99,102,241,0.34) |

桌面风格是缺省模式，主体默认不透明度 19%，标题栏 30%，标题栏 RGB 为主体的 56%，边框为白色 9%，文字为白色加黑色 27% 轻阴影，文件选中使用蓝色 #3B82F6 (32%)。七色主体令牌如下；旧系统主题与六种预设仍可选择，已保存键保持语义。

| 桌面预设 | 主体 RGB |
| :---- | :---- |
| 桌面灰（默认） | #000000 |
| 桌面红 | #F7787A |
| 桌面橙 | #FFB260 |
| 桌面绿 | #7EE660 |
| 桌面青 | #64D7E3 |
| 桌面蓝 | #7E9DEE |
| 桌面紫 | #CD6DE3 |

说明：所有格子均支持 **0% \~ 100% 连续不透明度滑块**（当不透明度调至 `0%` 时保留文件图标和标题文字，悬停时浮现微弱边框/标题栏，实现极简无框视觉），并支持“全局统一样式”或“单格子自定义覆盖”。

### **3\. 桌面便签六色双模色板（自动适配浅色/深色主题）**

| 色系名称 | 浅色模式主体底色 | 浅色模式顶栏/色条 | 浅色主文字色 | 深色模式主体底色 | 深色主文字/顶栏 |
| :---- | :---- | :---- | :---- | :---- | :---- |
| **暖鹅黄（默认）** | \#FFFBEB | \#FDE68A | \#3F341D | \#2B2618 | \#FEF3C7 / \#5C4D1F |
| **薄荷绿** | \#ECFDF5 | \#A7F3D0 | \#1C3D31 | \#182922 | \#D1FAE5 / \#1F513E |
| **晴空蓝** | \#EFF6FF | \#BFDBFE | \#1E3454 | \#182334 | \#DBEAFE / \#1E3F6B |
| **樱花粉** | \#FDF2F8 | \#FBCFE8 | \#4C2238 | \#2E1B26 | \#FCE7F3 / \#66294A |
| **薰衣草紫** | \#F5F3FF | \#DDD6FE | \#332559 | \#231E33 | \#EDE9FE / \#463573 |
| **极简白 / 石墨灰** | \#FFFFFF | \#E5E7EB | \#1F2937 | \#202227 | \#E5E7EB / \#32363E |

便签操作菜单提供极简白／石墨灰、樱花粉、暖鹅黄、薄荷绿、晴空蓝五种常用色样，附名称和当前配色勾选。薰衣草紫保留于更多配色及默认配色高级设置，所有已保存色板的明暗模式映射和存储键保持有效。

### **4\. 待办优先级与日历语义色**

* **待办优先级**：高优先级 `#EF4444`（红）、中优先级 `#F59E0B`（琥珀黄）、普通优先级 `#6B7280`（中性灰）、已完成勾选态 `#10B981`（翠绿 \+ 删除线 \+ 55% 降不透明度）。  
* **日历语义色**：今日圆环 `#2563EB`（深色及使用白字的桌面风格 `#3B82F6`）、法定节假日「休」角标 `#10B981`、调休上班「班」角标 `#EF4444`、农历与非当月日期文字降低至 50% 不透明度。桌面透明日历保留 18 DIP 直径、1.5 DIP 蓝色圆环，在其外侧复用 1 DIP 正文色描边，保证壁纸为相近蓝色时仍能识别今日。

# **4\. 技术栈选型（已锁定：C\# .NET 11 Native AOT）**

| 候选方案 | 静置内存预估 | 安装包体积 | AI Agent 开发适配度 | 评估结论 |
| :---- | :---- | :---- | :---- | :---- |
| 方案 A：Rust \+ windows-rs \+ Direct2D | 5 \~ 15 MB | 3 \~ 8 MB | 中高（编译器强约束，前期借用检查迭代略多） | 备选。轻量与性能天花板，可继续参考 PecoFence 架构设计 |
| 方案 B（已锁定）：C\# (.NET 11 Native AOT, C\# 15\) \+ CsWin32 \+ Direct2D | 12 \~ 25 MB | 10 \~ 20 MB | 最高（C\# 与 Win32 P/Invoke 生态成熟；.NET 11 CLI 与常驻 MSBuild Server 显著提速 Agent 构建循环） | 最终选定方案。支持周期至 2028-11-14（与 .NET 10 LTS 一致），具备 Native AOT 共享接口分发优化与 x86-64-v2 指令集红利 |
| 方案 C：C++20 \+ Win32 / Direct2D | 5 \~ 12 MB | 2 \~ 5 MB | 中低（COM 引用计数与内存泄漏调试成本高） | 淘汰。不适合纯 AI Agent 自动化开发 |

# **5\. 系统模块架构与内存预算**

全系统划分为 6 个低耦合模块，总常驻内存预算控制在 14 \~ 30 MB（极简模式下可压至 15 MB 以内）：

* **桌面底层宿主与渲染引擎（Host，4\~8 MB）**  
  * 职责：挂入桌面底层窗口树、拦截 Win+D 保持可见、多屏 Per-Monitor DPI 适配、双击空白隐藏/显示、Direct2D / DirectWrite 硬件加速绘制。  
  * 关键 API：FindWindowEx、WM\_WINDOWPOSCHANGING、WS\_EX\_TOOLWINDOW、Direct2D、DirectWrite。  
* **格子布局与叠加引擎（Fence，2\~4 MB）**  
  * 职责：格子创建/缩放/吸附、卷帘折叠、贴边隐藏、多标签页叠加、图标/列表视图切换、按显示器 ID 持久化 layout.json 布局快照。  
  * 关键 API：MonitorFromWindow、SetWindowPos、JSON Schema。  
* **文件监听与自动归类引擎（Watcher，1\~2 MB）**  
  * 职责：同时监听当前用户桌面、公共桌面（Public Desktop）及所有映射目录；执行一键整理与新文件自动分流规则。  
  * 关键 API：ReadDirectoryChangesW / FileSystemWatcher、SHGetKnownFolderPath。  
* **Shell 桥接与缩略图缓存（ShellBridge，3\~6 MB）**  
  * 职责：调起系统原生右键菜单、实现跨应用标准 OLE 拖拽、异步提取文件图标/缩略图并执行 LRU 内存回收。  
  * 关键 API：IShellFolder、IContextMenu / IContextMenu2 / IContextMenu3、IDropSource / IDropTarget（CF\_HDROP）、IShellItemImageFactory。  
* **桌面轻办公组件（Widgets，2\~5 MB）**  
  * 职责：支持粘贴图片的便签、待办勾选、月历与定时提醒；本地数据读写与同步目录监听。  
  * 关键 API：OpenClipboard（CF\_DIB）、WIC 图像降采样、SQLite。  
* **极速本地搜索服务（Search，2\~5 MB）**  
  * 职责：全局热键呼出搜索浮窗、检索全盘文件与快捷方式；空闲后释放浮窗 UI 资源。  
  * 关键 API：RegisterHotKey、Everything IPC / DeviceIoControl（USN Journal） / SQLite FTS5。

## **核心数据流**

* Watcher → Fence（文件增删改与自动归类事件）  
* Fence → Host（提交格子与图标重绘/布局指令）  
* ShellBridge → Fence（提供图标缩略图、原生右键菜单与 OLE 拖拽能力）  
* Widgets → Host（复用底层桌面挂载与透明/亚克力渲染通道）  
* Watcher → Search（增量更新本地索引）  
* Search → Host（快捷键呼出全局搜索浮窗）

# **6\. 开源参考项目**

* **PecoFence（DayuanJiang/PecoFence）**：Rust \+ Apache 2.0，静置仅数 MB 内存，已实现毛玻璃格子、Live Folders 文件夹映射、格子标签页叠加、Peek 搜索、通配符自动归类及 CLI 控制接口。可重点参考其桌面挂载与格子交互架构，在其基础上补齐图片便签、待办与日历。  
* **DesktopPossible（DevPossible/DesktopPossible） / DesktopFences（digitalsleuth/DesktopFences）**：C\# 生态开源实现，可重点参考其桌面图标接管、Shell 右键菜单调用、多屏布局备份与恢复逻辑。

# **7\. Windows 底层核心难点与 AI Agent 避坑规范**

以下规范必须在编码阶段强制执行：

* **兼容 Win11 24H2+ 窗口树变更**：禁止硬编码旧版 Progman \-\> 0x052C \-\> WorkerW 逻辑。必须动态探测 SHELLDLL\_DefView 所在的真实父窗口，兼容 Progman 与 WorkerW 两种层级；拦截 WM\_WINDOWPOSCHANGING 锁定 Z-Order 处于底层，并为所有格子与组件窗口设置 WS\_EX\_TOOLWINDOW 避免出现在任务栏与 Alt+Tab。  
* **原生桌面图标安全接管与恢复**：通过 SHGetSetSettings 或控制原生 SysListView32 隐藏系统图标；程序必须注册退出钩子（含托盘退出与崩溃看门狗/重启自检），确保退出后自动恢复系统原生桌面图标可见。  
* **文件监听防抖（Debounce）**：监听目录变更必须内置 100\~200ms 防抖与合并队列，防止大文件复制或临时文件写入触发高频重绘。  
* **必须使用系统原生 Shell 菜单与标准 OLE 拖拽**：严禁自绘简陋菜单替代系统右键菜单（会丢失压缩软件、Git、微信发送等扩展项）；拖拽必须基于 CF\_HDROP，确保格子内的文件可直接拖入浏览器、微信等外部应用。  
* **图形句柄与图片内存上限**：缩略图缓存必须设置固定容量 LRU 并及时释放 HBITMAP / GDI 句柄；便签贴入的高分辨率图片在磁盘保存原图，渲染时必须通过 WIC 按当前显示尺寸降采样，防止内存暴涨。  
* **多屏分辨率变更回退**：布局 JSON 按显示器设备 ID 与分辨率分组保存，检测到副屏断开或分辨率缩小导致格子越界时，自动夹紧（Clamp）回可视工作区。  
* **.NET 11 / C\# 15 与 Native AOT 兼容护栏**：项目锁定 `net11.0` / `net11.0-windows` 与 Native AOT（开启裁剪与 AOT 分析器警告），所有第三方 NuGet 包（如 CsWin32、SQLite AOT 封装、JSON 源生成器）在引入时必须实测 `dotnet publish` AOT 编译通过；禁止盲目猜测或凭记忆手写未经编译器验证的 C\# 15 新语法，任何语法变更均须以真实 `dotnet build` 通过为准。

# **8\. 分阶段开发里程碑与验收标准（面向 AI Agent）**

* **M1：桌面宿主骨架与防翻车基座**  
  * 交付物：无边框透明/亚克力窗口挂入桌面底层、单实例互斥锁、免疫 Win+D、多屏 DPI 感知、托盘菜单、便携模式判定、安全退出恢复原生图标。  
  * 验收标准：连续触发 Win+D、锁屏解锁、插拔副屏后，窗口始终稳固于壁纸之上、普通应用之下。  
* **M2：格子引擎与文件监听**  
  * 交付物：枚举用户桌面与公共桌面、自绘图标网格/列表、格子新建/拖拽/缩放/吸附/折叠/贴边隐藏、多标签页叠加、文件夹映射、FileSystemWatcher 实时同步、双击桌面空白隐藏/显示。  
  * 验收标准：文件变更 200 ms 内可见更新；默认单映射格静置五秒后，宿主与守护进程合计工作集 ≤ 23,000,000 字节，优化目标为 20,000,000 字节。
* **M3：自动归类规则与 Shell 深度集成**  
  * 交付物：一键整理、JSON 自动归类规则引擎、原生 IContextMenu 右键菜单、标准 OLE 跨应用拖拽、系统桌面空白右键菜单注册。  
  * 验收标准：支持将格子内文件直接拖入浏览器上传；右键可正常弹出第三方 Shell 扩展。  
* **M4：轻办公套件（图片便签 \+ 待办 \+ 日历）**  
  * 交付物：独立桌面便签（支持 Ctrl+V 贴图与降采样显示）、待办勾选、桌面月历与定时提醒、本地 SQLite/JSON 存储及同步目录配置。  
  * 验收标准：截图粘贴至便签并固定于副屏，重启程序后位置与图片完整保留。  
* **M5：极速搜索与发布打包**  
  * 交付物：快捷键呼出全局搜索浮窗（Everything IPC \+ SQLite FTS5 降级）、应用快捷方式索引、开机自启、单文件/轻量化安装包打包。  
  * 验收标准：冷启动 \< 500 ms，全功能开启静置内存 ≤ 25 MB。

# **9\. 专项规划解答与实施方案**

## **9.1 最终技术选型建议与权衡**

在「AI Agent 全自动编码 \+ 调试」模式下，鉴于 `.NET 8` 与 `.NET 9` 已于 2026 年 11 月 10 日停止官方支持，新项目直接淘汰旧版本。综合对比后，最终选型权衡如下：

| 评估维度 | 方案 A：Rust \+ windows-rs \+ Direct2D | 方案 B（已锁定）：C\# (.NET 11 Native AOT) \+ CsWin32 | 权衡结论与 Agent 适配解析 |
| :---- | :---- | :---- | :---- |
| Agent 一次性编码通过率 | 中（约 65%） | 极高（约 90%） | Rust 的生命周期与 Win32 unsafe/COM 交互易导致编译器重试循环；C\# 类型系统与 P/Invoke 语料更丰富，且 .NET 11 默认启用 Native AOT CLI 宿主与常驻 MSBuild Server，显著加快 Agent 跑构建/测试的反馈速度。 |
| 运行时内存与体积控制 | 极致（5 \~ 12 MB） | 优异（12 \~ 22 MB） | 两者均远低于 25 MB 硬指标。.NET 11 引入 Native AOT 共享接口分发辅助器（shared dispatch helper）并将硬件基线提升至 x86-64-v2，机器码更精简高效。 |
| 复杂 Shell/COM 互操作 | 繁琐（需手动维护 COM 接口与裸指针） | 成熟简便（CsWin32 源生成器 \+ ComWrappers） | 涉及 IContextMenu3 消息子类化与 OLE 拖放时，C\# 生态的代码模板与 Agent 自动排错效率明显更高。 |
| 生命周期与语言特性 | 稳定 | STS 支持至 2028-11-14（与 .NET 10 LTS 截止日相同） | 可直接使用 C\# 15 union / closed 特性对格子状态机、文件事件与搜索结果建模，配合编译器完备性检查降低 Agent 漏分支概率。 |

**最终决策**：已正式拍板采用 **方案 B：C\# (.NET 11 Native AOT, net11.0-windows) \+ CsWin32 \+ Direct2D**，同时保留对 Rust 项目 PecoFence 的桌面挂载与交互架构参考。

## **9.2 项目目录结构（Repository Layout）**

```
DeskKit/
├── .github/
│   └── workflows/
│       └── build-test.yml            # CI 编译与自动化冒烟测试工作流
├── src/
│   ├── DeskKit.Core/                 # 核心数据模型、规则引擎、常量定义
│   │   ├── Models/                   # Layout, Rule, Widget, Note 等实体
│   │   ├── Engine/                   # 规则匹配器、排序算法、防抖器
│   │   └── Storage/                  # SQLite 仓储、JSON 序列化持久层
│   ├── DeskKit.Host/                 # 桌面底层宿主与 Win32 消息循环
│   │   ├── Interop/                  # CsWin32 P/Invoke 声明、COM 封装
│   │   ├── Desktop/                  # WorkerW/Progman 查找、Z-Order 锁定
│   │   └── Rendering/                # Direct2D 工厂、绘制上下文、透明窗口管线
│   ├── DeskKit.Shell/                # 系统集成层
│   │   ├── ContextMenu/              # IContextMenu 原生菜单桥接
│   │   ├── DragDrop/                 # OLE DropTarget / DropSource (CF_HDROP)
│   │   ├── Watcher/                  # 目录增量监听与去重合并队列
│   │   └── Thumbnail/                # WIC 图形降采样与 LRU 缓存
│   ├── DeskKit.Widgets/              # 轻办公独立组件
│   │   ├── Notes/                    # 图片/文本便签
│   │   ├── Todo/                     # 待办事项浮窗
│   │   └── Calendar/                 # 桌面日历与提醒
│   ├── DeskKit.Search/               # 极速搜索引擎
│   │   ├── Everything/               # Everything IPC 客户端
│   │   └── Fallback/                 # SQLite FTS5 本地增量索引
│   ├── DeskKit.App/                  # 应用程序主入口
│   │   ├── Program.cs                # 单实例互斥锁、便携模式探测、全局异常处理
│   │   ├── TrayIcon.cs               # 任务栏托盘图标与全局控制菜单
│   │   └── AppController.cs          # 各模块生命周期装配器
│   └── DeskKit.Cli/                  # 自动化冒烟测试控制台工具（用于 Agent 验收）
│       └── Program.cs
├── assets/                           # 静态图标、资源文件
├── tests/                            # 自动化单元测试与集成测试
│   ├── DeskKit.Core.Tests/
│   └── DeskKit.Engine.Tests/
├── global.json                       # 锁定 .NET 11 SDK 版本
├── DeskKit.slnx                      # .NET 新一代轻量 XML 解决方案格式（如工具链需要可兼容 .sln）
├── portable.flag.example
└── README.md
```

## **9.3 核心配置文件 Schema 与数据结构**

### **1\. 布局快照：`layout.json`**

```json
{
  "$schema": "http://json-schema.org/draft-07/schema#",
  "version": 2,
  "theme": {
    "mode": "system",
    "material": "acrylic",
    "preset": "obsidian",
    "global_opacity": 0.62,
    "corner_radius": 8,
    "icon_size": 32,
    "double_click_hide_icons": true,
    "search_hotkey": "Alt+X"
  },
  "displays": [
    {
      "device_id": "\\\\.\\DISPLAY1",
      "resolution": { "width": 2560, "height": 1440 },
      "dpi_scale": 1.25,
      "fences": [
        {
          "id": "fence-docs-01",
          "title": "常用文档",
          "rect": { "x": 100, "y": 80, "width": 320, "height": 450 },
          "is_collapsed": false,
          "is_pinned": true,
          "is_locked": false,
          "auto_collapse": false,
          "edge_auto_hide": false,
          "opacity": 0.85,
          "view_mode": "icon_grid",
          "icon_size_override": null,
          "sort_by": "name",
          "sort_order": "asc",
          "theme_override": null,
          "tabs": [
            {
              "tab_id": "tab-main",
              "name": "文档",
              "target_path": "desktop://documents",
              "is_mapped_folder": false
            }
          ]
        }
      ]
    }
  ]
}
```

### **2\. 分类规则：`rules.json`**

```json
{
  "$schema": "http://json-schema.org/draft-07/schema#",
  "version": 2,
  "auto_organize_new_files": true,
  "excluded_patterns": ["*.lnk"],
  "rules": [
    {
      "id": "rule-docs",
      "name": "文档归类",
      "target_fence_id": "fence-docs-01",
      "priority": 10,
      "conditions": {
        "extensions": [".docx", ".doc", ".pdf", ".xlsx", ".pptx", ".txt", ".md"],
        "name_patterns": ["*方案*", "*汇报*"],
        "match_type": "any"
      }
    },
    {
      "id": "rule-images-design",
      "name": "图片与设计稿分流",
      "target_fence_id": "fence-images-02",
      "priority": 20,
      "conditions": {
        "extensions": [".png", ".jpg", ".jpeg", ".webp", ".gif", ".svg", ".psd", ".ai", ".sketch", ".rp"],
        "match_type": "extension"
      }
    }
  ]
}
```

### **3\. 本地轻办公数据库：`deskkit.db`（SQLite DDL）**

```sql
-- 便签数据表
CREATE TABLE IF NOT EXISTS notes (
    id TEXT PRIMARY KEY NOT NULL,
    title TEXT,
    content_markdown TEXT NOT NULL,
    image_paths TEXT,           -- JSON Array: 存储图片在数据目录下的相对路径
    pinned_display TEXT,        -- 绑定的显示器 DeviceID
    pos_x INTEGER NOT NULL,
    pos_y INTEGER NOT NULL,
    width INTEGER NOT NULL,
    height INTEGER NOT NULL,
    bg_color TEXT DEFAULT '#FEF3C7',
    color_preset TEXT DEFAULT 'warm_yellow',
    font_size INTEGER DEFAULT 14,
    opacity REAL DEFAULT 0.95,
    is_topmost INTEGER DEFAULT 0,
    is_collapsed INTEGER DEFAULT 0,
    edge_auto_hide INTEGER DEFAULT 0,
    is_deleted INTEGER DEFAULT 0,
    created_at INTEGER NOT NULL,
    updated_at INTEGER NOT NULL
ℹ);

-- 待办事项表
CREATE TABLE IF NOT EXISTS todos (
    id TEXT PRIMARY KEY NOT NULL,
    list_name TEXT DEFAULT 'default',
    content TEXT NOT NULL,
    is_completed INTEGER DEFAULT 0,
    priority INTEGER DEFAULT 1, -- 1: Normal, 2: Medium, 3: High
    due_date INTEGER,
    repeat_rule TEXT,           -- 周期重复规则（如 daily, weekdays, weekly 等）
    created_at INTEGER NOT NULL,
    completed_at INTEGER
);

-- 日程事件表
CREATE TABLE IF NOT EXISTS calendar_events (
    id TEXT PRIMARY KEY NOT NULL,
    title TEXT NOT NULL,
    start_at INTEGER NOT NULL,
    end_at INTEGER NOT NULL,
    remind_before_minutes INTEGER DEFAULT 15,
    remind_type TEXT DEFAULT 'toast',  -- 'toast' | 'dialog'
    repeat_rule TEXT,
    color_tag TEXT DEFAULT 'work',
    created_at INTEGER NOT NULL
);

-- 全文检索降级表
CREATE VIRTUAL TABLE IF NOT EXISTS search_index USING fts5(
    file_name,
    file_path UNINDEXED,
    extension,
    is_directory UNINDEXED
);
```

## **9.4 M1 阶段详细设计文档与 AI Agent 任务清单**

### **核心 Win32 调用与技术实现流程**

1. **单实例控制与退出机制**：  
   * 调用 `CreateMutex(NULL, TRUE, "Global\\DeskKit_SingleInstance")`。若 `GetLastError() == ERROR_ALREADY_EXISTS`，则向已存在实例发送唤醒指令并立即安全退出。  
2. **安全接管与还原系统桌面图标**：  
   * 采用 `SHGetSetSettings` 切换 `fHideIcons` 标志，并通过 `SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, ...)` 广播通知 Explorer 刷新；  
   * 在进程注册的 `AppDomain.ProcessExit`、`SetConsoleCtrlHandler` 以及未捕获异常过滤器中，无条件执行恢复逻辑，确保系统桌面图标重新显现。  
3. **动态桌面挂载（兼容 Win11 24H2）**：  
   * 调用 `FindWindow("Progman", NULL)`；  
   * 向 `Progman` 发送未公开消息 `SendMessageTimeout(progman, 0x052C, 0xD, 0, SMTO_NORMAL, 1000, &result)` 触发生成包含桌面图标的 `WorkerW`；  
   * 调用 `EnumWindows` 查找类名为 `WorkerW` 且拥有子窗口 `SHELLDLL_DefView` 的窗口句柄；  
   * 获取该 `WorkerW` 的后一个同级 `WorkerW` 窗口（即壁纸与图标之间的层级）。如果未启用动态 WorkerW，则直接挂载至 Progman 之上。  
4. **Win+D 免疫与层级锁定**：  
   * 宿主窗口样式设置 `WS_EX_TOOLWINDOW`，并移除 `WS_EX_APPWINDOW`；  
   * 拦截窗口过程 `WndProc` 中的 `WM_WINDOWPOSCHANGING` 消息：  
     * 读取 `WINDOWPOS* lpwp = (WINDOWPOS*)lParam;`  
     * 强行赋值 `lpwp->hwndInsertAfter = HWND_BOTTOM;` 且剔除 `SWP_HIDEWINDOW` 标志，彻底杜绝 Win+D 时的隐藏行为。

### **AI Agent M1 执行任务清单（Tasks）**

- [ ] **Task 1.1**：创建 `global.json` 锁定 `.NET 11` SDK，初始化 `DeskKit.slnx` 解决方案骨架，配置 `net11.0` / `net11.0-windows`、Native AOT（`<PublishAot>true</PublishAot>`、开启裁剪与 AOT 分析器）及 `Microsoft.Windows.CsWin32` 源生成包，并验证基础 AOT 构建与发布链路通畅。  
- [ ] **Task 1.2**：编写 `Program.cs`，实现 `Global\DeskKit_SingleInstance` 互斥锁检测与命令行传参逻辑。  
- [ ] **Task 1.3**：实现路径解析器，检查当前运行目录下是否存在 `portable.flag`；动态初始化 `%APPDATA%\DeskKit\` 或 `./data/` 目录结构。  
- [ ] **Task 1.4**：编写 `DesktopManager` 类，封装 Win32 接口动态定位当前系统的壁纸底层父窗口，并完成宿主底板窗体的挂载。  
- [ ] **Task 1.5**：在宿主窗体拦截 `WM_WINDOWPOSCHANGING` 消息，实现 Z-Order 锁定底层的防翻车机制。  
- [ ] **Task 1.6**：实现系统托盘模块（TrayIcon），提供「重启桌面图标」、「退出桌匣」等基础上下文菜单。  
- [ ] **Task 1.7**：注册进程退出与未捕获异常回调，实现桌面系统图标被隐藏后的强制自动恢复逻辑。  
- [ ] **Task 1.8**：编写 `deskkit-cli --ping-host` 冒烟指令，自动化验证宿主窗体句柄状态与 Z-Order 层级。

