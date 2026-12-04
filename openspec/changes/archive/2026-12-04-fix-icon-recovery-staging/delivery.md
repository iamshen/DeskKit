# 交付

提交信息：fix(host): 修复图标恢复快照的临时文件竞态


## 自然故障定位

在 Windows Sandbox 22621.3296 使用 `1471a7a` 同源 Native AOT。临时诊断包保留原启动行为，额外把异常堆栈写到隔离来宾缓存。先用新基线诊断包做六次普通与强杀重启，未复现。对原版按图片四窗、搜索、设置、混合正常/强杀、资料轮换完整重放六轮后，再单独重开已保存图片的便签，实际重现原生启动错误。

异常为 `FileNotFoundException`，栈是 `SafeFileHandle.CreateFile → FileStream..ctor → IconRecovery.WriteSnapshot → TakeOver → MountedDesktop`。固定名称的 `FileMode.Create` 已失败，尚未执行发布改名，无异步读者栈。前一轮已用真实句柄等待守护退出，当前目录迁移在重开完成后，`PathResolver` 检查用不同的随机名。Windows 内部为何在该固定路径的 Create 打开时报告不存在，当前证据没有确定。修复避开固定暂存名复用，保留已验证的正常发布方式。[自然异常堆栈](natural-startup-stack.json) · [诊断源码生成器](startup-diagnostic.py) · [短重启对照](diagnostic-quick-restarts.jsonl)

## 原始序列同源复验

按与故障复现相同的 `1471a7a` 源码、额外堆栈记录、正式 MSI 安装和六轮文本/图片配对重放，唯一产品差异是暂存修复。候选 App SHA-256 `c138e1f6c527c5181c85e357817c9aa4b19d1e0341931b4c0fe59b4f1549694d`。六轮含正常与强杀退出，原生桌面均恢复。最后重开已保存图片的便签，34.55 ms 发现格子，148.03 ms 发现托盘，255.38 ms 发现便签，290.0 ms 托盘可应答且图片可读。实际缩略图为 120 × 68 屏幕像素，屏幕中心命中便签。未出现启动对话框或异常堆栈，程序正常退出，Explorer 恢复原偏好和列表。[完整同源数据](fixed-1471-four-window.jsonl) · [重开与照片像素](fixed-1471-reopen.json)

## 当前候选的正常与强杀恢复

`b248d47` 上的正式 App、CLI 和守护由 SDK 11.0.100 发布 Native AOT，构建同源 MSI。候选 App SHA-256 `b8a05b861e364dc6c3910102d2215f7799571dee5b33caf63d4a86219e77236f`。在同一实际安装、同一缓存内连续启动六次，第一轮通过原生粘贴保存图片，后续五轮均真实恢复图片。每次接管后核对已发布凭据的版本、启动时刻、所有者 PID，原生列表与偏好均确实切换到接管态。第四轮紧接第三轮强杀启动，旧守护顺利结束（退出 0），新凭据准确属于新进程。第五轮独立强杀后等待守护退出 0，实际 Explorer 列表和原偏好恢复。各次正常结束同样通过。[当前候选逐轮记录](fixed-current-restarts.jsonl)

第二轮预先制造三类文件。旧版固定 `.bin.tmp` 被一个无共享的真实 Windows 句柄锁住，新启动成功，旧文件原文在解锁后保持，下一轮才清除。具有本用户前缀和 GUID 的未发布碎片被删除。同一前缀但不具备合法 GUID 的文件保留。这几轮读取并核实不同进程各自的有效恢复凭据。

`dotnet test DeskKit.slnx -c Release --nologo` 已通过 57 项。用候选真实 AOT 的 `icon-watchdog.ps1 -Published <解出的目录>` 单独验证释放退出 0、强杀退出 0、损坏快照保持并退出 1、错误 owner 不确认。最新主线整合见提交父节点，本案的宿主恢复代码及探针与候选发布一致。

## 复跑

将候选真实 MSI、Windows x64 Python 及标准库和 [四窗验收](../2026-12-04-measure-installed-image-note/delivery.md)使用的 Python 依赖放入只读来宾目录 `C:\fixture`，额外放 `tests/smoke/installed-recovery-restart.py` 到 `tests` 子目录，再从登录命令执行同目录的 `run-installed-recovery-restart.ps1 -AppSha256 <App SHA-256> -StagingBoundaries`。来宾结果写入可写的 `C:\results`。自然异常采样使用同一个四窗登录命令，在旧 1471a7a 工作树运行归档诊断生成器，并读取来宾缓存的 `startup-error-*.txt`。
