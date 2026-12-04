## 1. 原生文件菜单

- [x] 1.1 接通 Host 文件命中与 Shell IContextMenu，核对取消、扩展消息及命令回传。
- [x] 1.2 原生 AOT 实测临时文件菜单和安全命令，验证格子标题栏菜单仍可用。

## 完成记录

Windows 11 22631，.NET SDK 11.0.100。

- 归档后 `openspec validate --all --strict` 退出 0，26 项通过。
- 基线 `f09ec7c` 的 Native AOT 桌匣在真实格子原生菜单中，通过 MSAA 选择临时文本文件的 `属性(R)`。实测两个进程显示准确匹配临时文件名的 Windows 属性对话框，退出码 0；同时验证第三方 `360压缩`、动态子菜单、键盘取消和标题栏菜单。记录含 `PROPERTIES native-dialog=visible temporary-file=verified`。
- 集成基线 `131575f` 下，`dotnet build` 退出 0，0 警告、0 错误。 `dotnet test` 退出 0，41 项通过。 `dotnet publish src/DeskKit.App -c Release -r win-x64` 退出 0，App 4,551,680 字节。
- `./tests/smoke/fence-context-menu.ps1 -RequireExtensionLike '*360*' -InspectOnly` 从集成后的 AOT App 启动独立预览并退出 0。临时文件及布局 SHA-256 均保持一致。

~~~text
NATIVE_MENU rows=37 properties=属性(R)
EXTENSION 360压缩
DYNAMIC_SUBMENU before=5 destinations=5
KEYBOARD native-menu=visible cancel=clean
HEADER layout-menu=visible file-and-layout=unchanged
~~~

集成后的同机远程会话未能稳定向弹出菜单传递自动化选择，完整模式在等待属性窗口阶段超时。菜单检查、扩展、子菜单内容与取消在该构建上均可重复验证。子菜单已有 5 个目的地，实测未观察到转发前后的数量变化。
