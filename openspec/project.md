# DeskKit 工程上下文

技术栈锁定 .NET 11 Native AOT、C# 15、CsWin32、Direct2D / DirectWrite。六模块预算用于分项规划，全功能静置总体验收上限为 25 MB。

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
  * **桌面空白处右键**：集成可开关的 DeskKit 菜单组——「一键整理桌面」、「新建格子」、「映射文件夹到桌面」、「新建桌面便签」、「隐藏/显示桌面图标」、「呼出快捷搜索（Alt+X）」、「DeskKit 设置中心」、「退出并恢复原生桌面」。  
  * **格子标题栏右键**：「重命名格子」、「新建标签页（或映射目录）」、「视图与图标大小（图标/列表；小/中/大）」、「排序方式（名称/时间/类型/大小）」、「自动折叠」、「贴边自动隐藏」、「锁定格子位置与大小」、「格子外观与透明度」、「解散当前格子 / 取消映射」。  
  * **格子内文件右键**：100% 透传 Windows 原生 `IContextMenu` / `IContextMenu3`（完整保留解压软件、Git、发送至、属性等所有第三方 Shell 扩展），并支持跨应用标准 OLE (`CF_HDROP`）拖拽。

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
