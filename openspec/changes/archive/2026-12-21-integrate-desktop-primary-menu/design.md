## Context

当前 DesktopMenuRegistration.cs 仅注册经典级联。截图 2、3 的目标是首次右键即可发现，不能靠用户先展开“显示更多选项”。

## Decisions

依据 [Microsoft Learn 的桌面背景声明](https://learn.microsoft.com/en-us/uwp/schemas/appxpackage/uapmanifestschema/element-desktop10-itemtype)，desktop10:ItemType 的 DesktopBackground 自 22621 起可用。[现代菜单接入文档](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/integrate-packaged-app-with-file-explorer)要求 IExplorerCommand 与应用标识。优先试验保留 MSI 的外部位置标识包、签名和系统 COM 代理宿主，实测扩展不进入 Explorer。不得用 Directory\\Background 扩大到普通目录。图 3 只证明入口可见，不能断定 WPS 使用上述技术。

检查现有安装是否有可部署的签名与包标识。标识包由发布端提供受信签名，MSI 按用户登记；普通右键开关仅修改自有命令可见性，标识包保留至卸载，避免等待 COM 代理清退。无法满足时保留经典级联并报告阻塞，不修改系统全局菜单策略。记录新装、已开启、明确关闭、历史状态未知四种迁移结果。历史状态未知保留现状并在设置给出开启入口。

## Risks / Trade-offs

Shell、App、每用户安装和卸载。便携版保持显式启用，不静默注册包。 仅使用隔离夹具，保留用户数据和设置。在 Windows 沙盒实测默认菜单、经典菜单、命令路由、禁用、升级和卸载。
