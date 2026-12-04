# 设计

原先以安装目录 EXE 执行清理的候选在缺 EXE 时使卸载报错 1721/1603。最终使用 MSI `Binary` 表中的 x64 DLL，按 Windows Installer 提交阶段运行，与已安装文件无关。动作以安装用户身份执行，通过 `RegOpenCurrentUser` 处理用户注册表，并以 `CustomActionData` 中的安装目标路径核对命令。仅完全卸载安排动作，主要版本升级跳过。未成功执行完卸载事务时不会运行提交清理。权限错误写入安装日志，提交清理无法完成时仍允许卸载结束。[提交动作与回滚](https://learn.microsoft.com/en-us/windows/win32/msi/commit-custom-actions) · [完全卸载与升级条件](https://learn.microsoft.com/en-us/windows/win32/msi/major-upgrades)

登录启动项只移除精确指向本安装的命令。Explorer 组必须有 DeskKit 所有权标记，再逐项检查带引号的程序路径和桌匣动词格式。混合组保留外部或其他副本的命令，移除全部自有命令后仅删除空的自有组。安装动作不操作 AppData。MSVC 只用于构建 MSI 内的 DLL，正式便携 ZIP 与安装的四个原生文件内容相同。
