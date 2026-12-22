# DeskKit 主控交付流程

1. 主控从 HANDOFF.MD、PRD、正式规格和活动提案恢复上下文。按 M1–M5 路线自主排序、审阅、实施与复验。[M1 父案](changes/archive/2026-12-04-m1-desktop-host-foundation/tasks.md)记录从 Stage 0 到桌面宿主交付的子案与实测证据；[M2 父案](changes/archive/2026-12-04-deliver-fence-engine/tasks.md)记录格子引擎的集成数据和实机待验项。[M3 父案](changes/archive/2026-12-04-deliver-shell-integration/tasks.md)记录整理和 Shell 功能，以及浏览器物理拖放、Explorer 点击和映射格拖入证据。[M4 父案](changes/archive/2026-12-04-deliver-widget-suite/tasks.md)保留副屏实测缺口。
2. 一个可独立验收的成果建一案，案内步骤共用 tasks.md。在仓库根运行 openspec list，查相关能力避免重复。以上海日期命名 YYYY-MM-DD-动作-具体对象，运行 openspec new change <名称>；创建日期、目录名和 proposal.md 须一致。
3. 从 main 创建 change/<名称> 分支，先完成 proposal、specs、design、tasks、delivery 五件套。主控审阅范围、依赖与预期输出后实施。tasks.md 是唯一进度清单。主控可调用子 Agent 独立复验，由主控负责最终决定与集成。
4. 先执行 openspec validate <名称> --strict，再从真实入口验收。后续代码任务按改动范围编译、实际运行并做必要的人工核对，继续执行适用的 AOT、性能和发布要求。发布检查使用 scripts/checks，仅在用户明确要求时新增或扩充单元测试、集成测试或测试脚本。进行中的任务沿用原范围和验收清单。文档改动核对内容和链接，schema 变更另验模板解析。记录环境、操作、预期与实际结果、缺口及所用命令的退出码。失败项保持未勾选，修复后复验。
5. 完成后同步已交付的规格并用 openspec archive <名称> --yes 归档。核对 git status 和范围，按路径暂存，以 git diff --cached 审阅实际提交；用 delivery.md 的消息一次提交。git switch main 后 git merge --ff-only change/<名称>，核对两分支提交相同。若 main 前进导致不能快进，先整合新基线，再重新审阅并复验。
6. 主控连续推进至 PRD 交付指标实测达标，包括 ≤25 MB、冷启动 <500 ms、Windows 桌面交互、退出与强杀恢复、AOT 发布包。各里程碑采用可用实机的可重复观测并保留环境与实测值。M1 显示验收以系统显示桌面往返、层级与几何读回、显示通知和各屏实际 DPI 为准。推送远端、公开发布、系统安装、破坏性操作另行授权。

归档后执行 openspec validate --all --strict；正式规格的 Purpose 应描述能力用途。
