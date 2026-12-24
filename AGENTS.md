# DeskKit 工程准则

- 全功能静置内存 ≤ 25 MB，冷启动 < 500 ms。设置中心按需创建，关闭即销毁并释放内存。禁止 Electron、CEF、常驻 WebView2。
- 禁止向 explorer.exe 注入 DLL 或 Hook SysListView32。动态探测 SHELLDLL_DefView 的真实父窗口，仅在自身窗口拦截 WM_WINDOWPOSCHANGING 锁定底层 Z-Order，设置 WS_EX_TOOLWINDOW。正常退出和异常崩溃后均须自动恢复原生桌面图标。启动时检测 WPS kdesktop、腾讯桌面整理、酷呆桌面、Fences 的冲突。
- 桌面格子、便签、待办、日历、Alt+X 面板必须遵循 PRD §3.6 与 openspec/specs/design-tokens.md 的 Direct2D / DirectWrite 排版、几何尺寸、明暗色板，以 96 DPI 为基准，按 Per-Monitor DPI V2 缩放，支持 0%～100% 透明度与单格样式覆盖。禁止自行改变色值和像素间距。格子内文件右键 100% 透传原生 IContextMenu / IContextMenu3，跨应用拖拽使用标准 OLE（CF_HDROP）。
- 锁定 net11.0 / net11.0-windows、C# 15、可执行产品项目 <PublishAot>true</PublishAot>，开启裁剪与 AOT 分析器警告。引入任何第三方 NuGet 包（含 CsWin32、SQLite AOT 封装）必须实测 dotnet publish AOT 通过。union / closed 等语法以真实 dotnet build 结果为准，禁止凭记忆猜测。
- 产品 DeskKit，主程序 DeskKit.exe，互斥锁 Global\DeskKit_SingleInstance。数据在 %APPDATA%\DeskKit\，缓存与日志在 %LOCALAPPDATA%\DeskKit\。程序旁存在 portable.flag 时分别切换到 ./data/、./cache/。严格保持 Core / Host / Shell / Widgets / Search / App / Cli 七项目边界，职责见 README。
- 代码改动前核对 openspec/ 正式规格和相关本地提案，只改当前 Task 涉及模块。记录实际验收结果与未验证项。有提案时更新 tasks.md，失败项保持未勾选。Stage 0 由主控验收，AOT 通过后自主推进 M1 至 M5，无需逐里程碑人工审批。
- 使用简体中文沟通。项目工作前阅读 HANDOFF.MD，记录可复用且已验证的经验。UI 保持简洁、一致和可访问，保留必要控件标签与可访问名称，重要状态不能仅依赖颜色。
- 页面设计时明确容器内边距、控件间距和分组留白，实现时按设计规格对齐。重点检查格子标题栏与分类栏之间的垂直间隔、工具图标间距及两侧留白。验收时在不同窗口宽度和 DPI 缩放下对照实际截图，确保文字、图标和选中下划线不贴边、不拥挤、不重叠。

- 仅新功能、架构调整和复杂重构按 [OpenSpec 流程](openspec/README.md) 为每项独立成果建立本地提案。普通修复、小幅 UI 调整和文档维护可直接实施。
- `openspec/changes/`（含归档）仅保存在本地，禁止强制添加到 Git。正式规格、配置、模板和工程文档继续随代码提交。重要验收缺口和可复用经验写入 HANDOFF.MD。
- 主控可委派子 Agent 独立验收；主控复核证据及差异，通过后本地提交并快进合并 main，连续推进至产品交付指标达标。

## GitHub 正式发布

1. 使用新的附注标签 `vX.Y.Z`，禁止复用或移动已发布标签。版本范围见 [构建说明](docs/build.md)。
2. 打标签前，将 README.md 的正式版本、MSI 和便携 ZIP 固定直链同步为目标标签，提交并合并到 main。直链使用 `releases/download/<标签>/<文件名>`。
3. 获得推送和公开发布授权后，先推送 main，再对该发布提交创建并推送附注标签，由 GitHub Actions 发布正式版并设为 Latest。
4. 确认 Actions 结果、Release 非草稿且非预发布、Latest 指向目标版本。实际下载 README 两个直链并按 SHA256SUMS.txt 核验。分别记录包管理器渠道结果。

## 测试与验收

- 推送前检查本次全部提交。仅含 README、工程说明、截图等纯文档改动，且无必需的 CI 检查时，在末次提交消息中加 `[skip ci]`。仍须核对文档、图片和链接。涉及代码、构建配置、脚本、工作流或发布的推送不得跳过 CI。发布提交及其标签不得带跳过标记。

- 以下规则用于后续任务。进行中的任务沿用原范围和验收清单。
- 优先交付产品功能。发布检查放在 `scripts/checks/`，本地产物放在根目录 `artifacts/`。仅在用户明确要求时，才在指定范围内新增或扩充单元测试、集成测试或测试脚本。
- 按改动范围编译、从真实入口运行并做必要的人工核对。记录操作、预期与实际结果。适用的 AOT、性能及发布要求继续执行。

## Git 工作树管理

- 普通提问和只读分析不创建工作树。常规修复和功能开发默认在原项目目录切换分支，切换前检查本地改动，禁止覆盖或丢弃未提交内容。
- 仅在确需并行开发或隔离验证时创建临时工作树。统一放在 `H:\worktrees\DeskKit-<任务名>`，不得散落在 `E:\Repos` 或系统临时目录。
- 任务结束后确认工作树已无人使用、需要保留的提交已合入或有分支引用。检查暂存、未暂存、未跟踪及被忽略的文件。有未保存的工作或用途不明的文件时保留并报告。
- 确认安全后用 `git worktree remove` 移除临时工作树，禁止强制删除。用 `git worktree prune --dry-run --verbose` 预览，确认目录确已失效且所在磁盘可用后再清理残留记录，最后用 `git worktree list` 复核。

## 模型分工（仅限 DeskKit）

| 角色 | 模型 | 推理强度 | 职责 |
| --- | --- | --- | --- |
| 主控 | gpt-6.2-astra | low | 划分任务、判断风险、最终审阅与集成 |
| 常规实现 | gpt-6.2-sol | medium | 按已明确的范围实施并自测 |
| 独立验收 | gpt-6.2-sol | low | 独立核对差异、复跑验收命令并报告证据 |

主控按需派发子任务，显式指定对应模型和推理强度。遇到复杂问题，由主控根据风险与排障证据决定是否提高推理强度或升级至 Astra 专项分析。范围扩大时由主控重新判断是否需要提案。

## Windows 沙盒验收

- 全机、所有工作树和子任务共用一个沙盒名额。仅主控通过 `pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration <配置.wsb>` 启动。子任务准备夹具和检查结果，不自行启动。禁止直接运行 .wsb 或 WindowsSandbox.exe。优先合并可复用同一来宾的用例，只有确需干净系统时才另开。
- 启动前取得全局互斥并检查 WindowsSandbox.exe 和 WindowsSandboxClient.exe。任一存在都不得新开。禁用网络与剪贴板重定向，输入只读，输出用本轮独立空目录。来宾脚本须在 finally 关闭来宾。
- 启动器退出、来宾写完结果或隐藏窗口都不能证明客户端已退出。只处理本轮父 PID、创建时间和进程身份匹配的已知关闭提示。断连时不提交反馈并记失败。未知弹窗、超时或归属不明时停止沙盒队列并排查，禁止反复重试、全局按键或按进程名批量结束。
- 每轮核对结果文件、退出状态以及启动器和客户端均为零，再放行下一轮。不得记录客户端完整命令行，其中含临时凭据。
