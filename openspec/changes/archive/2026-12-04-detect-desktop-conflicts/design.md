## Context

本案对应 M1 父案 1.4，在 DeskKit 修改 Shell 之前检查同一会话中的桌面工具。

## Decisions

- 只在当前 Windows 会话中检查固定的映像名。腾讯读取匹配映像的 ProductName（桌面整理）和 CompanyName（Tencent），酷呆读取 ProductName（Coodesker）。不扫描安装目录。
- WPS PRD 和社区记录了 /kdesktop 参数。仅对 wps.exe 或 ksolaunch.exe 查询 Windows 返回的命令行，按 Windows 参数边界识别完整的 /kdesktop 参数，再确认金山版本资源。也检查具有金山版本资源的 kdesktopservice.exe，该映像名见官方 12.1.0.16929 包。
- Stardock 的版本记录列出 Fences.exe。另检查系统桌面所在 Explorer 进程是否加载 Stardock 的 DesktopDock 模块，覆盖 Fences 启动器退出、桌面扩展继续运行的情形。读取已加载模块与文件产品信息。
- 检测器属于 Host，正常入口调用检测并由 App 显示系统提示，显示已识别的产品名并以 10 退出。成功路径不创建用来提示的窗口。
- Windows 冒烟通过自行启动的替身进程触发正常入口，检查提示、退出结果和原生桌面图标状态。

## Risks / Trade-offs

第三方版本可以变更进程或模块身份。Windows 在候选进程结束或拒绝访问时可能无法读取其信息，检测继续检查剩余候选项。第三方产品的运行期识别仍需从真实环境复验。
