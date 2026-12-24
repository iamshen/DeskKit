# 工程交接

## 月历今日彩蛋

- 桌面月历嵌入 Explorer，直接把子窗口作为弹卡所有者会把所有权交给桌面根窗口。用 GetAncestor 区分独立月历，嵌入时由月历显式关闭卡片。按 PID 枚举桌面子窗口查找月历，顶层查找卡片。
- 卡片长驻绘图对象时主进程实测约 47 MB，改用 WidgetDrawingIdle 后，打开卡片、点击印章并静置采样 21,913,600 字节。96 DPI 实装检查礼物按钮、印章、Esc 关闭和 Enter 重开，前后截图一致。混合 DPI、读屏、剪贴板实写和全功能性能矩阵待核对。500 条内容的来源和核验范围见 [资料索引](docs/daily-facts.md)。

## 设置中心与自绘菜单字体

- 设置中心保留模板字体计算 DLU，正文控件和按需创建页使用同一 DPI 下的微软雅黑 UI，数据目录框沿用模板字体以免截断。菜单测量和绘制共用同一字体。用 PrintWindow 对照常用页、外观页及格子和托盘菜单，检查字缘、路径末尾和快捷键。已核对本机 96 DPI，混合 DPI 待验。

## 格内 F2 原地重命名

- 编辑期间保存原路径，失焦后投递消息再提交，避免点击另一项时改错文件或在 EDIT 失焦回调中销毁控件。布局路径更新可能重建格子，回调返回后检查 disposed。
- 本机安装版用窗口消息核对 EDIT 焦点、选区、Enter、Esc、点击空白确认和同名纠错，并检查磁盘结果。远程会话无法读取前台窗口，物理 F2 和高 DPI 仍待验证。

## 桌面空白处与残留选区

- 格子高亮与 Explorer 的隐藏图标选区互相独立。原生列表隐藏后仍可用 LVM_GETSELECTEDCOUNT 读取选中数。仅在确认列表隐藏且有选中时，通过桌面 IFolderView.SelectItem(-1, SVSI_DESELECTOTHERS) 取消选择。空白左右键处理须独立于双击开关。
- win-x64 AOT 沙盒关闭双击隐藏，选中格内图片并在隐藏列表另选一项，点击空白。旧版高亮保留且原生选中数为 1，修复后高亮消失且计数为 0。重新选中后直接右键也归零。两版普通及 Shift 右键均显示桌面菜单，未复现实机弹出图片菜单，不能仅凭高亮判定菜单来源。

## 本地 OpenSpec 提案

- 切换到仍跟踪提案的旧分支可能覆盖被忽略的同名文件。先备份 openspec/changes/，切换时使用 `git switch --no-overwrite-ignore`。用 `git ls-files openspec/changes` 确认无跟踪项，用 `git check-ignore -v openspec/changes/archive/` 核对忽略规则。

## 原生命令菜单与图标提示

- GetSystemMenu 的句柄随窗口存活。直接写入临时自绘数据会让后续打开的菜单引用已释放的状态。每次弹出前读取当前命令和勾选，构造独立的临时菜单，关闭后销毁。切换便签配色、字号和月历置顶后重开核对勾选，再对比空清单和选中待办时编辑项的可用性。

- 为自有 HMENU 加 MFT_OWNERDRAW 时保留 MIIM_STRING。系统在 WM_DRAWITEM 后补画选中子菜单的白箭头，浅底会吞掉箭头。激活的子菜单入口用深底，普通行仍用浅底。用 GetMenuItemRect 实际指向视图与配色，检查勾选和箭头。高对比跳过自绘。
- 核对提示窗时按进程、Static 类和 WS_EX_NOACTIVATE 一起过滤。单按类名会计入待办和月历的静态标签。窄格子通过隔离布局指定初始宽度后读回，直接改窗口可能被布局恢复。

## 原生表单控件

- 原生组合框启用固定行自绘后，CB_SETITEMHEIGHT 要分别设置收起值（-1）和列表行（0）。只设列表行时，150% 模拟下规则字段仍高 24 px。模板创建和 DPI 变化共用 SizeRows，实拍同时检查展开与收起。DLU 容器与 DIP 行高不能整除时按客户区均分整行，避免在 125% 露出下一行的字头。保留 HASSTRINGS，按控件句柄分流 WM_DRAWITEM，避免截获导航和待办自绘。

- 只接入表单直接子控件。按需创建的设置项在创建完成后单独接入。可编辑下拉框内的 Edit 属于组合框，不能重复描边或在同级重叠检查中计入。独立月历的上个月会被系统赋默认按钮样式，浏览窗口明确禁用主操作强调。
- 输入框绘制前按实际客户区排除编辑内容，并保留滚动条。用鼠标、空格、Esc 和高对比主题复验。沙盒里按句柄直接查询 UIA 时原版也可能只得到 Pane，需同时读 MSAA 的角色、名称和状态。见[原生控件实拍](docs/controls.html)。

## 设置和提醒布局

- 原生模板分别换算位置和高度。首行与标题在 DLU 上恰好相接时，125% 模拟中相交 1 px。保留 2 DLU 余量，切页后检查实际可见控件矩形。多行提醒改回常规字重后重新读取 EM_GETLINECOUNT，再量正文高度。
- 备份实拍用隔离目录预置有效与无效 JSON，通过原生打开对话框的文件名编辑框输入全路径。旧确认选否，新确认关闭，核对设置仍在。TaskDialog 的展开项用 UI Automation 在目标窗口内操作，不能假定它是独立 Button。见[对照](docs/interiors.html)。

## 窗口框架验收

WS_EX_TOOLWINDOW 会隐藏标题图标并缩小关闭按钮，即使大小图标句柄均非零。只在无框桌面等工具窗口保留它。有框窗口要拍鼠标移开和悬停两种状态，保留窗口外缘，检查 WM_NCHITTEST 返回 HTCLOSE（20），再用 SC_CLOSE 核验关闭路径。见 [58 组对照](docs/window-frames.html)。

## 2026-12-22 缩放与提示

- 远程桌面和沙盒可能仅支持 96 DPI。即使配置返回的当前档位变化，也必须从新进程和窗口读回实际 DPI。当前 120/144 仅为隔离构建的应用排版模拟，9 pt 原生模板分别用 11/14 pt 近似，不能算物理缩放验收。见[对照报告](docs/scaled-ui.html)。
- 旧式是非 MessageBox 需发送否命令，WM_CLOSE 可能被拒绝。TaskDialog 的内部按钮窗口 ID 不能代替动作返回值。实拍用允许取消的关闭路径，并核对窗口销毁，禁止确认真实升级。

## 2026-12-22 原生弹窗

- 同一系统中只有独立进程弹出经典按钮时，检查该 EXE 的公共控件清单。CLI 与主程序复用 app.manifest 后，更新窗口已按系统主题显示。拍不同更新状态前先确认上一窗口句柄失效，否则会拍到旧提示。
- 静音提醒按原生编辑框折行数和实际行高判断。用 1、5、6、7、9 行检查短文留白、七行末尾和九行滚动到底。见 [实拍](docs/dialog-audit.html)。

## 正式版升级

- 旧公测托盘仅识别预发布，首次切换需手动下载。正式版 MSI 使用 X.Y.(100×(Z+1))。沙盒中从已发布的 1.0.22-beta.8 升级到本地 1.0.22（MSI 1.0.2300），两次安装均返回 0，数据目录标记保留，主程序响应正常。后续发布核对程序产品版本、MSI 数字版本和原有 UpgradeCode。

## 2026-12-22 发布检查

- 发布检查位于 scripts/checks。先运行 scripts/release.ps1，再用同一标签执行 scripts/package-channels.ps1 和 scripts/checks/package-channels.ps1。下文已移除的测试夹具仅供历史追溯，可用 git show f8423b5:<路径> 查看。

## 2026-12-22 界面验收

- 调整格子大小后 SaveBounds 会重建窗口。拖动结束须按 PID 和标题重新取得格子及按钮句柄再读 MSAA，见 tests/smoke/fence-category-narrow.py。跨进程 EDIT 用 WM_GETTEXT，等子控件初始化完成再检查日历错误焦点。
- 便签预览以内部偏移滚动。用 note-preview.py 对照 End、Home 前后像素，再用 note-preview-checklist.py --physical 命中滚动后的末项。GetScrollPos 无法反映隐藏滚动条后的实际内容位置。

## 2026-12-22 Chocolatey 公测推送

- beta05 在审时 beta07 返回 403，前者转为 Exempted 后原包重推成功。FindPackagesById 会漏掉待审的 beta07，须按标签查询精确版本。运行 scripts/checks/wait-chocolatey.ps1 验证跳号、轮询与失败保护。Submitted 仅表示已提交。

- v1.0.23 的 Chocolatey 作业 159085436284 返回 403。Git 默认版本倒序把 beta.8 放在同号正式版之前，误用已通过的 beta08 放行。改用 PowerShell [semver] 对原始标签倒序，再转 Chocolatey 包名。实查目标 404、1.0.22 为 Submitted，脚本进入 120 秒等待。旧标签重跑仍用旧脚本。补发工作流 retry-chocolatey-1.0.23.yml 由 main 独立检查上一版和目标，验证原工件后只重跑对应作业。通过 Actions 摘要和原运行的 run_attempt 核对进度。

## 2026-12-22 网格选中名称

- 展开名称须使用 FenceCells.Origin 的列坐标和单元宽度，使用视口左右边界会把高亮铺满整行。用 tests/smoke/fence-selection-label.py 单击第二行非首列，比较两侧像素并检查长名向下展开。

## 2026-12-22 普通格图标归属

- 桌面目录是共享数据源。按完整路径和标签 ID 过滤首次枚举与监听刷新，保留未激活标签的归属。新建普通格显式标识 manual，旧布局优先取 desktop://desktop。内部投放只在源拖动期间注册，等 OLE 返回后再重建窗口。
- 在 Windows Sandbox 运行 tests/smoke/fence-transfer.ps1 验证实际新建、拖动、重启、拖回和文件哈希。缩放测试在边缘内 6 DIP 取点，避开旧主题透明圆角。

## 2026-12-22 格子缩放热区

- 分层格子通过客户区捕获实现缩放，系统窗口边框尺寸不能表征客户区交互热区。统一以 8 DIP 命中、WM_SETCURSOR 与按下共用方向，原生子控件边缘 WM_NCHITTEST 返回 HTTRANSPARENT，内部按钮保留。纯几何矩阵覆盖 96/120/144/168/192 DPI 共 810 组。隔离沙盒用 `tests/smoke/fence-position.ps1 -Exe <发布程序> -CursorFeedback` 核对真实光标、捕获中方向、锁定和折叠及保存矩形，沙盒 96 DPI 实测通过。新格默认贴右，测试先向左拖动留出缩放空间。用实际指针拖动以免捕获期间合成消息与真实位置冲突。

## 2026-12-22 运行中升级 MSI

- 发现安装成功但桌面菜单设置返回 2、托盘消失时，查 RestartManager 10006 的 Pid 与安装前进程。磁盘版本不代表仍在运行的旧映像。MSI 在 InstallValidate 前按当前会话、安装路径和 PID 对挂载的 DeskKit.DesktopHost 子窗口发 WM_CLOSE，等待进程退出；同类顶层窗口只是显示观察器。不要单独关闭托盘。
- 回归用 tests/smoke/live-msi-upgrade.ps1，沙盒只读 C:\Input 映射 old.msi、new.msi 和脚本，独立空 C:\Output。检查 result.txt 和 live.log 的 UILevel=5、退出先于 InstallValidate、重启晚于 InstallFinalize。先等旧实例 WaitForInputIdle 再测试设置打开时拒绝升级。

## 2026-12-22 首页桌面实拍

- 沙盒复用 calendar_window.py 时放在 C:\fixture\scene 等至少两层的目录，避免 parents[2] 越界。用 ctypes 向便签和待办发送中文时，将 create_unicode_buffer 保存在局部变量中直到 SendMessageW 返回，否则指针可能失效导致乱码。最终以屏幕实拍核对文字，不能只看发送结果。

## 2026-12-22 签名准备

- 运行器能强制将 Node.js 20 操作切换到 24，成功状态仍可能带弃用注释。升级时核对上游 action.yml 的 runs.using，演练后查每个作业的 check-runs 注释和日志。下载校验使用独立目录，避免源文件掩盖漏传。

- 申请与获批分开，见 [接入清单](docs/signpath.md)。对实际 ZIP 解压后逐个读取 VersionInfo 和 Get-AuthenticodeSignature。CLI 的 Product 须显式指定，否则沿用程序集名。Guard 在 App 发布时从 FileVersion 和 InformationalVersion 生成原生版本资源。release.ps1 校验三个 EXE 的完整产品版本（含源码提交）、产品名和数字文件版本。身份包 Publisher 由 build-primary-menu.ps1 参数传入，须匹配实际证书主体。

- 签名演练只上传新目录下的 request，不能上传整份暂存目录。打包必须显式传入 --cleanup-dll，否则 package-installer.py 会重编清理 DLL。用 scripts/checks/signing-inputs.ps1 解开 MSI，比较 Binary/ShellCleanup 与输入的 SHA256。

## 2026-12-22 包管理器

- 托管运行器曾预装 WinGet 1.11.510，对三份 1.28 清单均报 schema header URL 警告并返回 0x8A150028。打包前用 Microsoft.WinGet.Client 的 Repair-WinGetPackageManager 更新旧客户端，1.30.320 严格校验、安装和卸载通过。未发布的失败标签保留原提交，恢复发布使用原始标签检出，禁止移动标签。

- 每次 WiX 构建的 ProductCode 可能不同，必须从同一发布 MSI 读取并用于 WinGet 识别和 Chocolatey 卸载。PowerShell 调用 MSI 视图 Execute 时要丢弃返回值，否则产品码可能混入空格。用 scripts/checks/package-channels.ps1 校验实际 nupkg、产品码与哈希，补交渠道复用原始工件。

## 2026-12-22 待办紧凑布局

- 待办标题栏菜单复用系统命令。桌面模式移除三个管理按钮，保留紧邻筛选、输入及列表的零尺寸标签以维持 MSAA 名称。用 tests/smoke/todo-desktop-layout.py 在隔离沙盒内核对三个名称、菜单禁用状态、折叠组及 180/260/340 宽度。不要用桌面模式下已移除的按钮句柄驱动操作。

## 2026-12-22 窗口图标

- EXE 和托盘资源正确仍可能出现默认任务栏图标。窗口类须注册 Icon 与 SmallIcon，原生对话框在 WM_INITDIALOG 调用 WindowIcon.Apply，提示框通过 WindowIcon.Message 保留警告符号。更新进程来自 CLI，打包时两个 EXE 都须通过 app-icon.py。验收时用 WM_GETICON 读大小句柄，为空再查 GCLP_HICONSM、GCLP_HICON。96 DPI 实测为 16、32 像素。

## 2026-12-22 桌面组件截图验收

- 便签 EDIT 去掉 WS_VSCROLL 后，ES_AUTOVSCROLL 仍能翻页，但沙盒实测滚轮不再移动。按系统滚轮设置发送 EM_LINESCROLL 或 EM_SCROLL，换字号和贴图缩小编辑区后用 EM_SCROLLCARET 保持插入点可见。用 80 行长文核对滚轮首行、20 px 字号贴图后的末行及预览右缘。
- 日历整行高度以 LB_GETITEMHEIGHT 的物理像素为准。用 tests/smoke/calendar-desktop-style.py 验证空、单条、溢出与删空。Python sqlite3 连接上下文只结束事务，清理 Windows 临时目录前须显式关闭连接。

## 2026-12-22 公测更新

- 仅通过 scripts/release.ps1 打包公测，脚本同时设置 DeskKitBeta、Version、FileVersion。MSI 第三段为修订号 × 100 + 公测序号，不能只变第四段。升级验收需将更新进程放在产品目录外，否则自身 CLI 被占用。断网沙盒用同源代码替换两处 HTTP 读取为本地夹具，向标题 DeskKit 的 DeskKit.Tray 发送命令 61，确认后核对新进程、产品版本与数据标记。PowerShell 传空标题可能找不到该窗口，来宾 ZIP 解压用 System.IO.Compression.ZipFile。

## 2026-12-21 接续入口

- 排查图标先比较进程启动与安装时间。磁盘 EXE 有图标不代表旧进程已重载。经典菜单还须检查自有注册的 Icon 值。MSI 文件外观和安装列表的 ProductIcon 分开验证。
- 沙盒中隐藏图标收起时位置查询会失败。用 tray.ps1 -OpenOverflowInSandbox 展开后验证重建与清理。
- 产品只显示 DeskKit。图标资源由 scripts/draw-app-icon.ps1 生成，scripts/checks/app-icon.py 对照发布 EXE。小尺寸不能全部用 PNG，实测会额外驻留 windowscodecs.dll 和 iconcodecservice.dll。改用 32 位 DIB 后两者不再驻留，新装 MSI 从 25,071,616 降至 24,522,752 B。验收菜单时应核对截图与实际点击记录，工作区尺寸不匹配可能跳过点击。
- 本地对照案依次为搜索 8ef627d、外观 5a8bf57、交互 1bf5421、轻办公 6de6e14、四页免登录设置 a66472c 和一级菜单 6e850cf。正式发行仍为 1.0.21。一级菜单已在沙盒实测。发布带一级菜单的安装包需受信签名，普通包保留经典入口。
- 原生窗口出现时 WM_INITDIALOG 可能仍在填充控件。等待可见、选中项与按钮就绪，操作后回读。重启后还须等置顶恢复。OLE 复制要在 Explorer 收到鼠标释放后再松 Ctrl，并核对两端哈希。四页设置的提醒开关由常用页 392 打开。
- Native AOT 复训用 SDK 的 `-p:_InstrumentReachability=true` 加临时 `--codegenopt:JitNoInline=1`。仅传 `--reachabilityinstrument` 无法生成 reach.mprof。分阶段排序用 SymEnumSymbols 批量取 RVA，与逐方法查询结果一致。复训保留原 3,937 项前缀作为输入，完整顺序 19,148 项。见 [排序复验](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-21-align-local-desktop/native-layout.md)，性能只测非插桩成品。
- 沙盒 TEMP 可能含 WDAGUT~1，设置写入绝对路径会展开为 WDAGUtilityAccount。settings-navigation.py 先检查根目录恰有一个且为绝对路径，再用 samefile 核对真实目录，其他设置仍逐项比较。原生自绘列表保留 LBS_HASSTRINGS，配合 MSAA、方向键和 check-navigation.ps1 的实屏色带共同验收。
- 断网升级验收见 2026-12-21-align-local-desktop 的 verify-offline.py。整理撤销替换 layout.json 时可能短暂独占文件；在原超时内重新读取，缺失或锁定都不能判为已恢复。首次连续操作、重启与带资料升级须分列，合计包含守护。整分钟日历刷新也会重建绘图资源，用 WM_TIMER 0xD403 单独复现，核对时钟文本、屏幕和 residency-clock-tick.json，不能只看常规静置截图。
- 原生格子重命名/搜索复用同一对话框时，EDIT 的初始 EN_CHANGE 可能早于 WM_INITDIALOG 设置 GCHandle。消息处理先检查窗口状态非零，防止 Native AOT 在未初始化句柄回调中以 C0000409 退出。用 `tests/smoke/fence-rename.py` 和 `tests/smoke/fence-filter-actions.py` 复验原生输入、空重命名拒绝、空搜索清除、取消与真实目录变化。
- 映射格在可见时注册 OLE 目标，隐藏和销毁前撤销。在拖入时才绑定当前目录的 Shell 目标；Shell 优化移动可返回效果 0。用原生 `tests/smoke/ole-file-data --drop-target` 复验目标变更及解绑，用 `tests/smoke/explorer-fence-drop-sandbox.ps1` 验证来宾 Explorer 的复制、移动、冲突和取消。DefView 即使原生列表隐藏仍能拦鼠标，列表可见的空格布局还可能遮住独立组件。透明底板保留在 DefView 后，只有自有有限交互子窗口放到前面。便签在切换顶层与桌面子层后须重建 WS_EX_LAYERED 和原 LWA_ALPHA，再首显同步重绘，否则可能命中自身 HWND 却只有壁纸、PrintWindow 为黑。22621 来宾 180910 修复后空格便签中心实际命中，屏幕 #FAF8EA、PrintWindow #F2EEDF，暖黄色体像素通过。原生菜单探针须并查命中与实际颜色；用 `tests/smoke/browser-file-drop-sandbox.ps1` 核对 Win+D、Edge 拖放和原生图标恢复。
- 仓库 E:\Repos\DeskKit，1.0.21 发布源码基线 7026d0e，交接和验收文档另有提交。先核对 git status -sb、git log -5 --oneline、git worktree list，有本地提案时再运行 openspec list。旧工作树数量多，部分旧引用损坏，不批量清理。使用 git -c gc.auto=0 commit 和 git -c gc.auto=0 merge --ff-only。不要从旧工作树继续发布。
- 先读 AGENTS.md、openspec/README.md、docs/specs/DeskKit-PRD-v1.md §8 和当前任务相关正式规格。用户已授权主控按仓库模型分工自主验收、本地提交和快进，逐案无需询问。保留真实桌面文件、剪贴板和设置。遵守 f14074d 沙盒规则，只能主控串行用 scripts/run-sandbox.ps1，确认启动器和客户端都退出，禁止直接开 .wsb。混合 DPI 双屏、手动锁屏和热插拔按实际覆盖记录，不要求用户准备设备。
- M1～M3 父案已归档。M2 旧案中的 20 MB 已调整为优化目标，单映射格静置五秒的宿主加守护门槛为 23,000,000 B。M3 的 [Explorer 拖入](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-04-verify-explorer-drop-into-fence/delivery.md)和 [Shell 父案](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-04-deliver-shell-integration/tasks.md)有实测。M4 [父案](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-04-deliver-widget-suite/tasks.md) 已归档，30/31，4.19 已通过，4.6 副屏固定、跨 DPI 和重启仍未实测。M5 [1.0.18 搜索六组回归](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-21-verify-mounted-everything/delivery.md)已验证无参宿主 Everything 和禁用后的 FTS5。预览缓存为 data/cache，便携宿主为根目录 cache。缺席与超时使用隔离预览。
- [1.0.21 发布证据](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-21-verify-release-7026d0e/delivery.md)。SDK 11.0.100，主工作树 publish/DeskKit-7026d0e-win-x64.msi 和同前缀 -portable.zip。历史复验脚本见该提交的同目录，当前发布检查见 scripts/checks/。22621 六轮安装态四窗最高 24,338,432 B、362.44 ms，最慢像素 167.3151 ms。1.0.20 原位升级后 24,391,680 B，余量 608,320 B。22631 单格最高 21,241,856 B、189.9294 ms。
- [分数缩放越界修复](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-21-clamp-widget-physical-bounds/delivery.md) 已在 1.0.21 验收。窗口位置和尺寸分别取整可多出 1 px，按最终物理工作区限制，dotnet run --project tests/smoke/widget-placement -c Release 可复验 150 组模拟几何。
- [1.0.19 交付清单](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-21-audit-release-1-0-19/delivery.md) 已关联五阶段历史证据、同包单格与实装记录。[PRD §7 离屏图标 LRU](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-21-bound-fence-icon-lru/delivery.md) 已实现，每格 16 项及 64 KiB 上限，已通过 1.0.20 正式包回滚测试。回滚比较先恢复相同悬停状态，读取超时仅在临时副本运行 inject-first-request.py 后测。[规则格式预置](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-21-add-archive-media-rule-presets/delivery.md) 已进入 1.0.19。[M2 提前拆批修复](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-21-respect-directory-merge-window/delivery.md) 已进入正式包。1.0.17 [原始 CLI](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-21-check-directory-batch-boundary/delivery.md) 40 组有一组提前拆批。Timer 回调须用单调时钟补等剩余时间，不能仅依赖名义 100 ms。修后 40/40 合并，三轮宿主最高 21,319,680 B、134.4098 ms。历史暖目录 [206.0849 ms 超限及复测](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-21-trace-warm-folder-latency/delivery.md) 与提前拆批的关联未证实。保留原像素上界，不扣 PrintWindow。
- **下一步** 1.0.21 已核对至 64a47d1，后续从最新 main 检查增量，按 PRD 逐项对照正常入口、原始证据及本地 main。若产品变化则重建 win-x64 Native AOT 双发布和正式包，复测 ≤25,000,000 B、冷启动 <500 ms、退出恢复和升级。不要把环境缺口勾成通过，也不要重复已通过且基线不变的沙盒测试。

## 可复用经验

- WPS 12.1.0.26373 x64 参考调研需单独授权联网。在干净来宾用 ksolaunch.exe /kdesktop /StartFrom=desktop_shortcut 下载 office6\wpsdesktop.exe，核验金山签名后直接运行并点击开始整理。仅见进程不代表已启用。关机前在映射外校验截图，finally 使用 shutdown.exe /s /t 0，最小来宾和装机轮均 lost=False、退出码 0、双进程归零。此前强制关机出现过 0x80072746，因果未确认。

- 最小映射格实测退出后，临时 EXE 可能短暂拒绝删除。仅对本轮 TemporaryDirectory 的 PermissionError 每 100 ms 重试，3 秒后仍失败则上报。用 [清理测试](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-21-trace-warm-folder-latency/check-cleanup.py) 加便携 EXE 路径验证临时占用与持续失败。

- 缺省安装实测首次可用前有 7 个文件缺失异常，失败读取到捕获合计约 0.25–0.28 ms。Win32 预检的同源 MSI 反序与已有配置对照没有稳定收益。并发换配置夹具用同卷父目录暂存后原子替换，停止写线程再枚举文件，避免夹具本身的 WinError 2。见[启动缺省文件实测](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-04-measure-missing-startup-files/delivery.md)。

- 提醒扫描只读，回执表在真正投递后按需写入。稳定回滚库可缓存首次可能提醒的下界，须同时核对文件标识和事务代数。达到下界、WAL 或未知版本时恢复原扫描。不可持久打开 SQLite。安装复验用 `run-installed-reminder-polling-sandbox.ps1 -VerifyTimers` 读五秒周期计数并覆盖同尺寸同 mtime 换库。

- 待办折叠读取用一条 SQLite 语句共享窄匹配集，计数、搜索定位和显示行处于同一快照。复验须覆盖仅有历史的清单、旧数据 NULL、并发 WAL 及搜索命中完成项。[折叠读取与窗口实测](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-read-folded-todo-summary/delivery.md)。

- 实际 MSI 四窗可在 Sandbox 登录命令给安装探针增加 `-WorkingSetPages`，连续读宿主原始合计和分类，之后才做便签 `PrintWindow`。22621 的像素读回短时触达约 3.1–3.3 MB，静置样本须在调用前记录。带保护页的私有区仅作候选栈线索。见[1.0.11 页归因](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-attribute-current-installed-m5/delivery.md)。

- 每用户 MSI 升级验证按固定 UpgradeCode 用 Windows Installer API 读前后唯一产品和版本。Sandbox 的 HKCU 卸载显示名可能查不到已成功安装的产品。先用旧版正常打开便签，再对 SQLite、配置、布局和原图做升级前后指纹，最后以新版正常入口复核窗口及图标恢复。[1.0.13 升级证据](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-verify-release-1fc086d/delivery.md)。

- 图片便签四窗用 `run-installed-desktop-sandbox.ps1 -ImageNoteSha256 <安装包应用哈希>`。同真实 MSI 在来宾内粘贴 1080p PNG，先采宿主与守护，再读图像像素和屏幕命中。首次可用计时在粘贴之前。1520×873 工作区让较高窗口先摆放，可保留真实四窗尺寸和无遮挡验证。快速重开若托盘曾出现后消失，先读原生错误对话框；安装态已定位到固定 `.bin.tmp` 的 CreateFile 打开失败，发生于便签恢复前。恢复写入使用本次 GUID 的 CreateNew 暂存；用 `run-installed-recovery-restart.ps1 -StagingBoundaries` 复验锁住旧文件、清理孤立暂存和真实桌面恢复。

- 输入归因用普通安装的独立置顶便签区分无焦点显示、取焦、真实输入和失焦。搜索实际失焦可能自动销毁，探针发送关闭前先读回 HWND 是否有效。设置常规页本身就可能触达共享输入映像，首次成本需按窗口顺序测。

- 同进程短寿命 STA 试验在来宾真实点击原生 EDIT 并输入 Z。关窗、退出辅助 STA 消息泵及 OleUninitialize 后三个进程均仍保有 2.68 MB 输入映像，主 STA OLE 正常；保留现有编辑窗口结构。[辅助 STA 实测](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-measure-short-sta-input-residency/delivery.md)。

- 单个十二文件格加守护的静置测量用 `tests/smoke/minimal-fence-residency.py`。先读进程原始工作集再跑 IPC 和像素，避免把诊断调用触碰的页算入静置。真实 MSI 零便签用隔离来宾，Windows 22621 来宾与 22631 主机安全挂载分别报告。四窗实际 MSI 的刷新从静态采样后开始，用同一路径的实际稳定 Shell 位图校准，比较合成 RGB 并忽略未用的 alpha。刷新错误在三轮工作集和恢复均写出后汇总。 无参 MSI 的慢像素可从外部逐次记录文件操作、PrintWindow 和拷贝的 QPC 及实际匹配。读回区间用于判断观测成本，不能反推窗口提交时刻。

- Windows 11 22631 的 Desktop Acrylic DWM 属性在普通和分层子 HWND 均返回 `0x80070006`。格子使用只读 `IDesktopWallpaper` + WIC 取样，在现有 D2D 路径合成真实壁纸模糊；`python -X utf8 -B tests/smoke/fence-material.py --verify-system-wallpaper --evidence <新目录>` 用合成硬边保存原生对照，不导出用户壁纸。

- 设置中心的原生控件 ID 跨页保持，冒烟先用 `tests/smoke/settings_window.py` 选择页面再操作。跨进程读取编辑框当前草稿用 `WM_GETTEXT`；`GetWindowTextW` 可能只读到旧窗口文字。
- 设置页的动态原生控件用对话框当前字体及 MapDialogRect 定位，保持直接子窗顺序可保留 Tab 和 MSAA 标签查找。装机对照常规页子窗 75→19、首次可用快约 33–40 ms。全页切换会支付创建成本，全页驻留收益不稳定。见[设置页按需创建实测](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-defer-settings-page-controls/delivery.md)。

- 整理规则的原生列表拖动用 `python -B tests/smoke/rules-editor.py` 验证。若当前线程无法读取输入桌面的鼠标位置，`GetCursorPos` 可返回 5；将 `DESKKIT_RULE_SMOKE_KEYBOARD_ONLY=1` 可继续验证原生上下移动按钮、持久化和分类刷新，输出明确标记未执行鼠标路径。

- 手动重建在缓存目录创建新 SQLite 库后同目录替换旧文件。Windows 目标拒绝删除共享时 `File.Move` 可返回 5（Access Denied），重建在后台短暂重试。AOT 后用 `python -B tests/smoke/index-rebuild.py` 验证损坏恢复、取消和占用失败时的旧缓存保护。

- Everything 联动实测 `python tests/smoke/quick-search.py --everything` 只查询工作树内带随机唯一文件名的临时文件。运行中的索引可能延迟收录新文件，脚本反复查该唯一名称。`--files --fallback` 和 `--files --timeout` 分别复验隔离实例缺席和无回执。

- 文件索引冒烟用 `python tests/smoke/quick-search.py --mounted --files`，验证范围隔离、缓存增量和实际 Explorer 打开与选中。普通快捷搜索冒烟显式配置 `search.index_roots: []`，避免读用户默认文件夹。

- 快捷搜索使用内存 FTS5 trigram，少于三个 Unicode 字符走同表字面匹配。AOT 发布 App/CLI 后运行 `python tests/smoke/quick-search.py` 和 `--mounted`，验证热键注册与释放、键盘打开临时便签/待办及源库只读。在 RDP 22631，`SendInput` 可能返回 5，脚本默认从 `WM_HOTKEY` 复验面板消息路径。

- 桌面空白级联使用 `DesktopBackground\Shell\DeskKit.DesktopMenu\ExtendedSubCommandsKey\Shell`，顶层必须显式登记 `ExtendedSubCommandsKey` 值指向自有子树。私有蜂巢能读取内嵌动词时 Explorer 仍可能只显示顶层标签，使用 `explorer-desktop-menu-sandbox.py` 实际点开级联复验。隔离验证用 `RegLoadAppKeyW` 创建私有蜂巢。AOT 发布 `tests/smoke/desktop-menu` 并传入发布版 `DeskKit.exe`，可验证同路径已启用注册升级、动词管道转交和便签冷启动/重启。测试使用空布局便携副本及其本机 SQLite DLL，短暂持有正常实例锁。

- 映射格在可见时注册 OLE 目标，隐藏和销毁前撤销。在拖入时才绑定当前目录的 Shell 目标；Shell 优化移动可返回效果 0。用原生 `tests/smoke/ole-file-data --drop-target` 复验目标变更及解绑，用 `tests/smoke/explorer-fence-drop-sandbox.ps1` 验证来宾 Explorer 的复制、移动、冲突和取消。Explorer 隐藏 SysListView32 后，空 DefView 仍能拦鼠标。仅在原生列表实际隐藏时把自有交互窗口排到空视图前，保留透明底板在后。用 `tests/smoke/browser-file-drop-sandbox.ps1` 核对真实命中、Win+D、Edge 拖放和图标恢复。
- 沙盒关机确认框会让 WindowsSandboxClient.exe 在启动器退出后继续驻留。按 [AGENTS.md](AGENTS.md) 使用 [统一入口](scripts/run-sandbox.ps1)，加 -CheckOnly 可无启动检查互斥和残留。每轮复核两类进程均为零，不能只等 WindowsSandbox.exe。

- 格子文件菜单从 `IShellFolder.GetUIObjectOf` 获取 `IContextMenu`，保留父文件夹及 PIDL 直至命令结束。菜单跟踪期间只对子类化自有 HWND 转发 IContextMenu3/IContextMenu2 消息。 `tests/smoke/fence-context-menu.ps1 -InspectOnly` 可复验远程会话的原生菜单、扩展和取消，完整模式另需输入桌面接受选择。

- 格子标签条的捕获处理先于普通移动缩放。离线屏回退格的新建与选择标签、标题锁定和折叠使用 `ResolvedFence.StoredDisplay`，物理显示及焦点继续用 `Display`。同一 ID 存在于不同设备历史时，可用 `fence-offline-commands.py` 复验保存目标。合并成功须在保存普通位置前短路，标签释放或捕获取消后再重建窗口。用 `tests/smoke/fence-tabs.ps1` 在独立预览验证标题合并、标签切换重启、取消和拖出；PowerShell 判断 HWND 时显式比较 `[IntPtr]::Zero`。

- `GetMonitorInfoW` 的 `MONITORINFOEXW.szDevice` 对应 `fixed ushort[32]` 后按 UTF-16 读取。Native AOT 下默认编组的 `fixed char` 曾把设备名截为一个反斜杠，使布局走离线回退。运行 `tests/smoke/layout-display-device.ps1` 比较原生枚举与系统读回。

- AOT 布局 DOM 往 `JsonArray` 追加派生节点时传入 `JsonNode`，避免命中反射型 `Add<T>` 并产生 IL2026/IL3050。用发布版 CLI 运行 `tests/smoke/layout.ps1`，在临时便携目录验证真实读写、未知字段和损坏文件保留。

- AOT 宿主健康协议采用 `JsonSerializerContext` 和必填构造参数校验，漏字段应归为协议异常。运行 `tests/smoke/ping.ps1` 同时核对真实窗口 PID、各退出码和共享管道的唤醒回执。

- Windows 上命名管道的 `CurrentUserOnly` 使用令牌 Owner SID。需要按账户隔离时，管道 Owner 和 DACL 显式使用 `WindowsIdentity.User`，并核实对端实际会话 ID。发布后运行 `tests/smoke/single-instance.ps1` 核对真实 DACL、重复启动回执和强杀后的锁释放。

- Stage 0 已验收。磁盘有 cl.exe 仍可能缺少已注册的 MSVC x64/x86 组件；用 vswhere 查询组件，使用 VS Installer 补全桌面 C++ 工作负载与 Windows SDK。复验 SDK 11.0.100 构建、测试、win-x64 AOT 发布和进程启动均成功，空壳 DeskKit.exe 为 1057792 字节。
- 便携模式先判定 portable.flag 再查 Windows Known Folder，避免在纯便携启动加载 Shell32 与 Windows Storage。用正式挂载性能脚本比较首次静置，并用 PathResolverTests 验证便携分支不访问配置路径解析器。
- 常规与便携路径在主程序启动时初始化。目录存在仍可能因 ACL 无法写入；探测文件使用独占创建和关闭时删除，在 Windows 临时目录对缓存目录用 `icacls /deny '*S-1-1-0:(WD)'` 复验，原生程序提示后退出 1。交互实机覆盖 Windows 内部版本 22631。
- 图标接管时 `SHGetSetSettings` 可更新 Shell 偏好，但 22631 上原生列表仍可能可见。用 `ShowWindowAsync` 后核对 Explorer 列表可见性；已挂载的跨进程子窗口在有界等待中用 `PeekMessage(PM_NOREMOVE)` 派送 Explorer 的同步消息。捕获已排队的宿主 `WM_CLOSE`，先恢复图标再销毁窗口。`tests/smoke/recovery.ps1` 同时验证偏好和窗口，覆盖两次托盘重启后各仅保留一个守护。
- PRD §9.3 的 notes DDL 混入 ℹ。归档保持原字节；可执行定义使用 openspec/specs/data-schemas.md，已通过 Python json.loads 和 SQLite 内存库 executescript（含 FTS5）验证。
- Win11 22631 上，只有 PerMonitorV2 清单时，WS_EX_LAYERED 子窗口创建失败且 GetLastError 为 0。向清单加入 Windows 10/11 supportedOS 后重新 AOT 发布，mount.ps1 已从真实 EXE 读回 Progman 父层、正确 Z 序并正常关闭。

- Windows PowerShell 5.1 无 BOM 时可能用系统代码页解析 UTF-8 源码。含中文对话框标题、产品名或版本资源的 smoke 脚本保留 UTF-8 BOM，使用 powershell.exe -NoProfile -File tests/smoke/conflicts.ps1 复验真实标题与产品名。
- Win11 22631 的显示桌面会重新挂载 SHELLDLL_DefView。重挂自有子窗口期间若强制写 WINDOWPOS 的 Z 序，SetParent 可能静默失败；临时放行并读回实际父句柄，display.ps1 两轮往返已验证。
- 文件监听先订阅再枚举，避免两者之间漏掉变化。`FileSystemWatcher` 同一次写入可产生多条通知，按首个事件起 100 ms 合并受影响根，由消费者重读一级快照。`tests/smoke/directory-catalog.ps1` 用两个临时目录验证突发写入无重复输出、重命名和删除同步。

- 轻办公双端联调用 `tests/smoke/widget-sync-two-peers.py`，两端 Syncthing 各自创建配置，以专用 TCP 路径传输快照并切断连接。沙盒映射目录只放控制消息，避免测试直拷快照绕开同步服务。沙盒防火墙 PowerShell CIM 类在 22621 不可用，使用来宾 `netsh` 在私有地址上限定程序和端口。
- 手动拖拽使用动画当前滚动位置计算落点，格内换位只保存顺序，越过窗界转交 Shell OLE。`tests/smoke/fence-manual-sort.py` 验证拖动中滚动、取消和外拖交接，独立载荷验收用原生 `OleFileData.exe`。
- 原生格子 HWND 创建初期可能仍为 1×1，位置冒烟等窗口显示并读到实际大小后再注入交互。移动或缩放结束后，通过实际屏幕原点和 DPI 把 HWND 矩形换回 96 DPI 布局坐标，用 `tests/smoke/fence-position.ps1` 比较保存结果与窗口。
- 贴边裁剪用 `SetWindowRgn`，透明像素会被层级窗口命中测试穿透，所以用当前主题绘制原生细条，包括 0% 透明度的格子。`tests/smoke/fence-rollup.ps1` 同时读窗口区域和 `WindowFromPoint`，验证三边 4 DIP 细条、手动状态重启和悬停恢复。
- Native AOT 的入口线程默认建立 MTA，直接在该线程初始化 `IFileOpenDialog` 的 STA 会返回 `0x80010106`。宿主在原生创建的线程中维护 HWND 消息循环，目录选择、原生 OLE 调用和 WIC 在使用处建立并释放 STA。用 `tests/smoke/fence-mapping.ps1` 验证发布产物的目录选择、导航和取消映射。

- 格子逐像素透明层采用 Direct2D BGRA 预乘、DC 目标与 UpdateLayeredWindow。截图捕获屏幕 DC 不可用时，可用独立预览的 --frame 输出验证同一合成缓冲。fence-render.ps1 对照浅/深色、0%/100% 透明度、真实 DPI 与 Shell 图标。格子目录监听应在建立监听后再读一次，跨根合并以完整路径为准。

- 格子工作集的大头可来自硬件驱动和 Shell 图标扩展，单独删 DIB 不够。UpdateLayeredWindow 后可释放自有 DC、DIB 和 D2D/DWrite 目标，按需重建硬件帧。Shell 图标批量放进短生命周期同 exe 子进程，仍保留原生图标和覆盖。fence-memory.ps1 读真实工作集、捕获静置后选中重绘并复查无子进程残留。
- 原生 Shell 图标去重复核按每个真实路径的宽、高与全部 BGRA 字节，不能用后缀。默认 320×450 格子实见 20 个图标，十二文件正式夹具重复上界 45,056 B；D2D 位图已随绘图闲置释放。保留缓存，见[图标重复实测](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-measure-fence-icon-duplication/delivery.md)。
- 格子的 DirectComposition 独立试验用相同的 320×450 位图，22631 硬件和 22621 WARP 均增加静置工作集。透明角需显式窗口区域，WARP 释放设备后未保持改动像素。检查 WindowFromPoint 时确保自有窗位于无遮挡区域。见[合成路径对照](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-record-fence-composition-trial/delivery.md)。

- 22631 远程四窗探针观测到屏幕大小的同一共享映射随重排、隐藏和重显变化约 4.6 MB。结合 VirtualQueryEx 分配基址、页 Shared 标记和实际窗口状态分析，不从预算扣除映射。当前两轮 35 秒静置的私有无持续增长。[远程四窗驻留](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-attribute-four-window-shared-residency/delivery.md)。
- 四窗短流程可能一直没有自然 GC。用 `GC.GetTotalMemory(false)`、代际收集计数和 `QueryWorkingSet` 区分托管堆与绘图页。App 的 `System.GC.Gen0MaxBudget` 在 ILC 响应文件中核对，再用 `mounted-host-performance.py` 对照原始工作集、首次可用和文件名增删。
- 工作站并发 GC 可在 Native AOT 中用 DOTNET_gcConcurrent 实际切换。相同 MSI 并发关闭的普通四窗一降一升，两种大库静置都更高且一轮正式冷启动超线。后续采样保留默认模式，按实测后台收集及完整工作集判断。 [工作站 GC 对照](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-evaluate-workstation-gc-concurrency/delivery.md)。
- SQLite 同源 MSVC /O1 在两对正式安装都减少 307,200 B DLL 驻留，四窗仍超 25 MB，保留 NuGet 依赖。复查同类试验时保存 QueryWorkingSet RVA，核对 CFG 的实际 FID 表、旧库和完整守护口径。 [原生 SQLite 对照](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-evaluate-native-sqlite-size/delivery.md)。
- 用 `widget-private-page-attribution.py` 先读驻留，再按归档诊断补丁核对 Win32 活跃堆、托管标记区及 SQLite 分配。月历原生堆的活跃增量远小于驻留增量，搜索关闭释放了 SQLite 和绘图，主要新增的是尚未自然回收的托管区驻留。安全挂载和 MSI 的绝对值分别报告。
- 月历初开最大短时增量发生在首个真实 Direct2D EndDraw；待办共享目标已活跃时仍增加约 0.53–0.59 MB 私有页和 0.48 MB WARP 映像，之后现有闲置释放卸载。按窗口阶段复验，别把首绘峰值视为四窗最终可释放量。[月历首绘分段](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-attribute-calendar-first-show/delivery.md)。

- 在同一工作树撤回临时 AOT 诊断插桩时，复制回具有旧修改时间的源码可能令增量发布继续复用带探针的 EXE。更新时间或清理目标后重新生成原生代码，并核对产物哈希及诊断标记。[月历近期列表对照](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-merge-calendar-upcoming/delivery.md)。
- 月历默认堆的 `HeapOptimizeResources` 在装机三组均短时减驻留，首个方向键或关窗再重开即失去稳定收益。单次 API 小于 0.11 ms，首次方向键响应增加 1.18–7.14 ms。复查同类优化须同时记录无堆走查组和再用阶段。见[月历默认堆实测](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-04-measure-calendar-default-heap/delivery.md)。
- 应用快捷入口流式枚举在实际开始菜单 233 条时每次少分配约 26.7 KB，关窗驻留两对一升一降。保留原实现，避免把相邻预览重叠的样本计入结论。
- App 的 win-x64 Native AOT 发布默认使用 ILC 可达性训练顺序，三组同源真实 MSI 对照的四窗合计少 0.58–1.02 MB。可用 `-p:DeskKitUseTrainedNativeLayout=false` 禁用默认顺序，或用 `-p:IlcOrderFile=<路径>` 覆盖。源码或 SDK 更新后复训，在维护验收中用 `native-layout-order.py --check` 核对顺序和方法集。 MSTAT 可精确核对重载与泛型身份；已发布 AOT 对照的 3,183 个未匹配命中均无普通版独立体，驻留页共现不能补成执行覆盖。旧 Size 和稀疏采样未取得稳定收益。先用成品 PDB 确认 RVA，再用 `aot-image-layout.py` 和 `working_set_pages.py` 读原始驻留。Windows 22631 自带 SQLite 缺 FTS5，不能直接替换发行版。 3980b53 复训命中 87 个现订单外方法，主机少 25–29 个 .text 页，但总驻留未稳定下降，真实安装候选有一轮刷新超限。复训必须分别读 App 映像和宿主加守护的整体验收指标。
- Windows Native AOT 比较代码体积时，固定方法排序并检查 ILC 响应文件。SDK 11 的 `OptimizationPreference=Size` 配合 `IlcDehydrate=false` 只增加 `--Os`。三对真实 MSI 的 EXE 小 130,560 B，但 App 映像驻留各增加约 53–57 KB，四窗合计一减两增。见[代码生成对照](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-04-measure-aot-size-code/delivery.md)。
- 月历同月方向键只更新旧、新选择的日期，系统时间通知仍全量恢复日期名称。用原生计数区分 42 日期重复重绘和共享绘图目标建立，用 MSAA Name、真实焦点和今天环像素保留原生按钮行为。

- 同一桌面线程的待办行与月历格使用相同的软件 Direct2D 目标。共享时各次绘制重新绑定目标 HDC，最后一个绘图生命周期释放资源。用正式四窗交替配对核验私有工作集，再用 `widget-drawing-idle.py` 验证关闭月历后待办还能正常重绘。
- 待办行与月历格的系统色板按各自绘图生命周期复用，Windows 主题通知由顶层托盘转发给嵌入面板。来宾可比对通知前后窗口实际像素、焦点和主题查询计数。见[系统色板实测](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-04-reuse-widget-theme-palette/delivery.md)。

- 目录格子的 100 ms 合并窗口可用于提前恢复冷 Direct2D 资源。窗口线程先提交文件名和删除，异步 Shell 结果只补当前可见项。fence-refresh.py 以 QPC 标记实际层窗口提交，并以 PrintWindow 验证名称、图标和删除像素；采样上界与帧提交分开记录。冷 Shell 图标只有提前发送当前视口可容纳的实际路径才获得稳定减量。每批只尝试一个，读取器忙时跳过，发布时按可见文件完整身份采用。

- 22631 的分层格子 PrintWindow 2 单次约 70–82 ms，忙轮询可把约 110 ms 的真实提交误读到 250 ms。安全挂载先等本次原生提交，再验证同样名称、图标与删除像素，保留文件调用前 QPC 和未舍入像素上界。旧版仍能检出一次真实冷图标提交超过 200 ms。见[刷新计量分解](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-verify-mapped-fence-refresh-timing/delivery.md)。

- 启动图标读回用 `fence-startup-pairs.py` 同基线交替验证完整原生首帧、正文像素及托盘可用，另验空白、折叠、双格和读取器空闲退出。提前开进程或提前提交第一批路径的单格小幅变化无法跨到双格稳定复现。 读取器自退后须在已有请求门闩内按实例回收父进程的两端管道与进程句柄。用空闲前后 Windows 句柄快照验证，子 PID 从列表消失本身无法判定父端已回收。
- 同步监听首帧离群用 `tests/smoke/mounted-first-frame-trace.py` 记录同一 QPC 的原生提交、可见观察、首帧图标数和同步锁。同步锁在可用探针结束后观察。超过两秒且首帧缺图标时，用图标协议超时分段核对。
- 图标批协议用显式空值表示 Shell 确认无图标，响应中缺失的路径表示读取失败。格子仅对仍位于视口的失败项异步补读一次。用 `tests/smoke/fence-icon-recovery.py` 和案内注入脚本核对首请求故障、像素恢复及请求上限。

- 待办自绘原生列表需保留 `LBS_HASSTRINGS`，用 `LB_ADDSTRING` 提供辅助技术读取的完成状态和正文。`LB_GETITEMRECT` 以 `LB_ERR` 代表失败。`tests/smoke/todo-panel.ps1` 使用 MSAA 读名称，并通过 `PrintWindow` 默认标志从普通对话框读取勾选与删除线像素。

- 重复待办在同一 SQLite 事务内保留完成记录和唯一后续实例。每月重复需保留原定日号，避免 1 月 31 日经过 2 月后把周期永久改到 28 日。用 `tests/smoke/todo-panel.ps1` 复验短月、重启和 31 日恢复；`python -B tests/smoke/todo-reminders.py` 核对实际定时器、弹窗和 Shell 接受回执。

- 便签置顶窗口若与其他便签共享托盘 owner，Windows 会连带重排层级，曾使重启恢复的首张置顶失效。便签采用独立顶层工具窗或经宿主挂载为 Explorer 子窗口。用 `python -X utf8 -B tests/smoke/note-layer.py` 核对真实父层、图标层顺序、DPI 感知与重启。支持版本的双屏与跨 DPI 留作实机验证。
- Sandbox 的挂载测试需同时匹配 `DeskKit.DesktopHost` 类和 `DeskKit` 标题，显示观察窗共用该类。重启时等便签可见和置顶位生效后再断言窗口几何。`tests/smoke/note-explorer-drop-sandbox.py` 用 Explorer 的 UI Automation 读源坐标，以 SendInput 验证便签拖入 PNG 与 Win+D。
- 嵌入便签的原生 EDIT 可能命中而仍由 Explorer 图标列表持有焦点。等原生左键按下／释放处理结束后，只在自己的嵌入 EDIT 需要焦点时交接。验证焦点、物理输入和持久化用 `installed-note-focus-sandbox.py --standalone --require-interaction`。微软拼音另看实际组合结果，键盘 0x0804 和 Unicode 写入都不能替代拼音提交。
- 便签高亮或文字色跨越 Markdown 强调的一端时，按已配对边界写出相邻目标片段。保留原强调和字面分隔符，整组选区一次替换支持原生 Undo。用 `tests/smoke/note-crossing-formats.py` 复验取消和改色，`note-image-export.py --crossing-highlight` 验证真实导出。
- 同一个完整便签 HWND 可在普通顶层编辑期间提交微软拼音。只搬 EDIT 的独立顶层实验仍无提交。实际 Win+D 可能让 WorkerW 取前台而便签继续可见，编辑时以本窗口定时器读回并恢复原层级。用 `installed-note-ime-window-sandbox.py --require-interaction` 验证保存的置顶偏好、两张便签、Win+D 和原生图片粘贴。
- 多行原生 EDIT 的 `WM_SETTEXT` 不触发用户编辑的 `EN_CHANGE`。便签冒烟用 `EM_REPLACESEL` 验证防抖保存和关窗冲刷。`tests/smoke/note-windows.ps1` 验证原生 `WM_PASTE` 与 WIC。Windows 合成的 CF_DIBV5 可在 V5 头后重复 12 字节 RGB 掩码。先取得经典 DIB，再取得 V5，以经典 DIB 像素交叉验证 BMP 偏移。`tests/smoke/note-screenshot-sandbox.ps1` 在关闭剪贴板重定向的来宾中校验真实截图、Ctrl+V 和像素。
- 便签剪贴板图片使用一次流式复制，复制后释放剪贴板，再刷新文件和登记 SQLite。复验锁等待时，先等原生新建命令及位置写入结束，再从另一连接 BEGIN IMMEDIATE。见[来宾剪贴板与写锁证据](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-release-note-clipboard-before-write/delivery.md)。
- 便签 DirectWrite 正文保留工厂默认行距，避免用零高度和基线重设行距触发参数异常。 清单预览用 DirectWrite 同一排版的字形框定位，按 DPI 与滚动换算，失败框保留空位。用 note-preview-checklist.py 复验点击、键盘、撤销及原文。分层窗口的子控件像素用父窗 `PrintWindow` 后按子控件裁剪，见 `tests/smoke/note-preview.py`。
- 便签 `WM_SIZE` 只布局，拖动结束、DPI 变化和展开才触发图片读取。同一文件和视口复用当前降采样预览，卷帘收起释放像素。采样时等满 1 秒的绘图资源清退后再比较，用 `tests/smoke/note-residency.py` 分开私有驻留、映像页和窗口对象。
- 图片便签 PNG 解码完成后，验证有效 STA 并按非零宽限两次 COM 清退，WindowsCodecs 映射和约 520–532 KB 驻留均保持到关窗。有图像时优先定位模块生命周期而非看总驻留。见[真实 PNG 对照](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-measure-released-note-codecs/delivery.md)。
- 单张便签的窗口已存在时复用，首次显示按未删除 ID 点查，和全量枚举共用映射。大库原生夹具先启动空资料，再注入其余记录，可测新建、搜索和回收而不启动成千上万窗口。见[主键点查实测](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-open-note-by-id/delivery.md)。

- 便签附件异步 WIC 进程仅返回目标 BGRA。宿主或请求结束时关闭输入管道写端，子进程退出。完成消息先按全局编号、当前文件元数据、视口和 DPI 校验；同路径替换重新读取，坏图或删除终止。本机冒烟排开 UI 消息返回与实际像素到达时间。[验证和装机证据](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-evaluate-async-note-image-decode/delivery.md)。

- 轻办公快照用 SQLite Online Backup 捕获 WAL 已提交页，副本规范为 DELETE 日志模式。运行中导入先保留 SQLite 写事务，再复核本地提交版本并在同一事务导入，SQLite 自行管理活动 WAL。桌面嵌入后，子窗口的禁用状态不足以识别模态编辑，实际编辑作用域须覆盖对话框与保存。用 `python -X utf8 -B tests/smoke/widget-sync-live.py --mounted` 复验草稿、活动 WAL、并发写和同进程刷新。

- 托盘的 Shell32 调用采用按次加载与释放，隔离宿主的 Shell32 和 Windows Storage 驻留随之消失。恢复守护绕过 CRT 入口时需保留安全 Cookie 初始化和 CFG。M2 当前同源完整产品用 `minimal-fence-residency.py --default-only --measure-refresh` 测试。M2 按 23,000,000 B 上限逐轮验收，优化目标 20,000,000 B。实际 MSI 来宾 17.10–17.46 MB，22631 安全挂载 22.39–22.52 MB。可见分层窗口固定和随像素变化的两个私有区合计 2,764,800 B，均未命中已枚举 Win32 堆区。[M2 同源装机、挂载和像素](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-04-remeasure-m2-mapped-fence/delivery.md)。

- 正常宿主在缺少布局快照时会创建默认桌面格子并接管图标。便携测试若要保持真实桌面不变，应使用 tests/smoke/portable_fixture.py 预置含一个显示器、零个格子的布局快照；仅创建 portable.flag 或空 data 目录不足以隔离桌面。用 tests/smoke/portable-startup.py 测进程创建到托盘响应及恢复便签响应，勿将此空布局读数当作全功能启动指标。

- 搜索关闭后系统 Recent 的 Shell 映像页仍可驻留。用 tests/smoke/recent-residency.py 分测缺失目录、空目录和有效 .lnk。Recent 子进程在关闭或超时后停止，宿主按请求显式释放已取出的 stdin/stdout 底层流，避免 Process.Dispose 后遗留管道。复验用 tests/smoke/recent-worker.py 和[原生句柄对照](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-release-recent-worker-streams/delivery.md)。
- 同步刷新会替换打开搜索的索引任务。必须取消旧构建，等任务结束再释放取消源与可能生成的索引。用 `tests/smoke/search-sync-index.py` 连续投递真实快照，并暂停测试宿主自己的 Recent 子进程，复验旧进程退出、最新结果和关闭重开。

- 分层格子的标题动作使用原生 BUTTON 提供 MSAA，但按钮自身默认绘制会盖住已合成的像素。由 Direct2D 父窗统一绘制，子控件保留原生输入与可访问性并跳过绘制。鼠标在父窗与按钮之间转移时重新登记离开跟踪。fence-header-actions.py 用 PrintWindow、MSAA、原生菜单与隔离布局复验。

- 搜索查询已知文件夹在安全挂载夹具新增约 1.10 MB Shell32 / Windows Storage 页，真实 Explorer 接管早已加载这些页。先按 search-known-folders-residency.py 的正常非便携 Sandbox 入口复验，再决定是否迁移系统路径查询。
- 按需功能进程对照在打开、关闭、四窗和最终静置分别归总宿主、守护和所有后代。复查独立搜索时，秒级慢点早于控制读和索引入队，宿主内也能出现。实际物理前台固定后，专用读线程和无 owner 均没有稳定收益。外置打开时多约 17.6 MB，真实拼音后四窗仍超 25 MB，保留宿主内搜索。[控制等待与建窗证据](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-diagnose-search-control-dispatch/delivery.md)。
- 保留原生搜索窗、仅将面板 FTS 数据移至按需 CLI 的装机对照避免秒级首次响应。计入 CLI 与 `conhost.exe` 后打开期间多 27.60–28.14 MB，按打开前读数对齐后，四窗总驻留一升一降。见[搜索数据进程试验](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-04-evaluate-search-data-worker/delivery.md)。
- 面板 trigram 延迟到首个长词有短词打开收益，但 12,005 条待办实际装机短转长由约 6 ms 升至 343–384 ms，关窗私有驻留也增加。保留打开即在后台构建。复查须用物理 Alt+X 测短、长和转换，见[按需三元索引实测](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-evaluate-lazy-panel-trigram/delivery.md)。
- 核对 Direct2D 调用的 HRESULT 时先查看本仓库实际生成的 CsWin32 包装。以临时目录为 CompilerGeneratedFilesOutputPath，用 dotnet build src/DeskKit.Host -c Release -t:Rebuild -p:EmitCompilerGeneratedFiles=true 生成源码；ID2D1RenderTarget.CreateBitmap 的 void 包装会调用 ThrowOnFailure()，失败时后续缓存写入不会执行。

- Windows Sandbox 关机后映射输出有时仍保留原长度，内容却全是 NUL。来宾在关机前等主机确认，主机读取退出码与末行 PASS、排除 NUL 并将内容写入映射外独立副本后再放行。见[格外图标实测](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-05-keep-unfiled-desktop-items/native-session.txt)。

- 复测图标进程托管分配必须匹配控制台状态。继承控制台时双管道默认启动约 22 KB，脱离控制台约 47 KB。对纯二进制 BaseStream 显式指定无 BOM UTF-8，脱离控制台也约 22 KB。用中文路径、补充平面字符及真实工作进程异常退出核对协议。[实测](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-21-measure-icon-worker-launch/delivery.md)

## 新对话提示词

继续 E:\Repos\DeskKit。先读 HANDOFF.MD、AGENTS.md、openspec/README.md、PRD §7～8 和活动父案，核对本地 main、工作树和在途任务。以最新 main 为准，从 1.0.21 发布证据复核 M1～M5 正常入口与交付指标。先复验现有包，按证据补齐实际缺口。M4 4.6 未实测部分保留为环境边界，不阻塞其他工作。不要为重复验收启动沙盒。遵守单沙盒规则，保护真实桌面、剪贴板和设置。已授权主控按仓库分工自主委派、逐案验证、本地提交和快进 main，无需逐案确认。产品变动后重建 win-x64 Native AOT 包，复测文件到像素延迟、宿主加守护静置 ≤25 MB、冷启动 <500 ms、正常退出与强杀恢复和升级。若仅剩环境边界，汇报提交、证据、交付物和未覆盖项。
- 四窗性能要测首次连续操作后的宿主与守护总工作集。组件强制软件绘制会额外加载 d3d10warp.dll，改用格子相同的硬件优先与 DEFAULT 回退后，同来宾对照从 25,075,712 降至 24,399,872 B。独立预览或仅重启达标不能代替新装和升级八组实测。
- 格子分类文字与网格文件名都水平居中，只有多行网格文字需要顶部对齐。用 fence-category-spacing.py 测量标题栏与下划线间的文字上下留白。
