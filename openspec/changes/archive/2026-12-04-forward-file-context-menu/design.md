## Context

依据 PRD §3.3 的三级菜单定义与 [原生格子规格](../../../specs/desktop-fence-rendering/spec.md)。产品格子和隔离布局预览共用同一文件菜单入口。

## Decisions

- Host 通过 `WM_CONTEXTMENU` 与现有图标网格/列表命中计算找到文件项。键盘上下文菜单使用当前选中文件。标题栏仍由原有命令菜单处理。
- Shell 在调用线程解析绝对 PIDL，向所属 Shell 文件夹请求 `IContextMenu`。在自有格子 HWND 上临时转发 `IContextMenu3` 的动态子菜单、测量、绘制和菜单字符消息；旧扩展可使用 `IContextMenu2`。注册随原生菜单调用结束释放。[Win32 菜单消息契约](https://learn.microsoft.com/en-us/windows/win32/api/shobjidl_core/nf-shobjidl_core-icontextmenu3-handlemenumsg2)
- 菜单项由原生 Shell 填充。选中后按返回的命令偏移调用同一 `IContextMenu` 的 `InvokeCommand`。通过 Shift 请求扩展选项，取消时不执行命令。

## Risks / Trade-offs

具体命令随 Windows 和当前用户已安装的扩展而异。验收从临时文件打开系统属性；动态子菜单及第三方菜单以验收机实际返回的命令核实。
