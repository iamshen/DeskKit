# 断网与升级联合验收夹具

仅供主控通过仓库沙盒启动器执行。来宾内以 WDAGUtilityAccount 无参启动真实 DeskKit.exe，安装版使用每用户 MSI，便携版使用正式 ZIP。所有数据及桌面文件均为本轮来宾生成。旧包为 1.0.21（7026d0e），新版 MSI 需使用更高的 ProductVersion。

## 输入及启动

在映射到 `C:\fixture` 的只读目录准备以下文件。

- `old.msi`、`old.zip` 为 1.0.21 正式包；`new.msi`、`new.zip` 为候选正式包。候选 MSI 和 ZIP 的 App SHA256 须一致。
- `python\python.exe` 为离线 Python 3 运行时（含 SQLite、ctypes、zlib 等标准库）。
- 将仓库 `tests/smoke` 内容复制至 `tests\`。再将本案 `verify-offline.py` 与 `../archive/2026-12-21-verify-release-7026d0e/verify-upgrade.py` 复制到同一目录。复用旧案经验证的 MSI 注册、数据库与附件指纹，以及像素、恢复、驻留探针。
- 本案 `run-offline.ps1` 复制至输入根目录。

WSB 的网络、剪贴板重定向均禁用，输入只读，`C:\results` 映射至本轮独立空目录。来宾 LogonCommand 为 `powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\fixture\run-offline.ps1`。主控按 AGENTS.md 单一沙盒规则使用 `scripts/run-sandbox.ps1`，核对默认路由、来宾账户和环境、分阶段退出码与 JSON、PNG 文件完整性，复制结果至映射外后向 `C:\results\confirmed.txt` 对应的宿主文件写入确认。来宾在 finally 关机。本夹具不启动沙盒。

## 证据

- `fresh-installed/` 和 `fresh-portable/` 含首次桌面、四个设置导航页、外观与格子和轻办公高级页、实际文件与轻办公搜索、整理后的桌面和组件桌面 PNG。以原生窗口及实际桌面截图观察可用性。
- 两种 fresh 模式创建新便签、待办、日程，设置本地索引目录及轻办公同步目录，检查本地快照与数据库，通过托盘整理及撤销并比对真实文件哈希。正常退出后重启检查资料及原生控件，强杀后核对守护退出及 Explorer 原生图标恢复。账户与路由以结果文件实测为准。
- `upgrade-installed/` 和 `upgrade-portable/` 含旧版数据、布局、单格及全局透明度、映射、不同快捷键、已完成待办、原图指纹、额外文件。检查升级覆盖完成后、新版首次启动前的整个用户资料文件清单与 SHA256；启动后核对记录、配置、格子、附件及真实桌面文件，再测正常退出与强杀路径。每用户 MSI 注册前后附 Windows Installer API 实测。
- `performance-summary.json` 汇总 <500 ms、≤25,000,000 B 和升级映射格追加/移除像素 ≤200 ms 的门槛，任何未通过均使脚本的最终性能检查失败。
- 复杂的同步冲突/双端刷新场景、MSAA 键盘和用户主动应用新版外观撤销由各自专用探针补充。此处不以截图代替可访问性与回归断言。

Python 代码通过 AST 语法检查，PowerShell 来宾脚本通过 Parser.ParseFile；真实产品结果须由主控运行后核对，未执行前不标记为完成。
