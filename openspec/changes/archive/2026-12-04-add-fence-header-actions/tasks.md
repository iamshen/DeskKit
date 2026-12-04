## 验收

- [x] 1. 标题右侧显示随悬停淡入的折叠及设置动作，键盘与辅助技术可识别和调用。
- [x] 2. 在 Native AOT Windows 正常格子会话验证按钮、卷帘持久化、菜单和相关回归。

Windows 11 22631、单屏 96 DPI、SDK 11.0.100。`dotnet publish src/DeskKit.App -c Release -r win-x64` 退出 0，产出 7,240,192 B 的 DeskKit.exe。使用临时便携数据和一个可见映射格，测试结束通过托盘退出。

- `python -X utf8 -B tests/smoke/fence-header-actions.py --app <EXE> --mounted` 从正常挂载入口验证。`PrintWindow` 像素在原生悬停消息后淡入和淡出，Microsoft Active Accessibility 读回 `收起格子`、`展开格子`、`格子设置`，角色为按钮且有默认动作。原生按钮通知打开现有标题菜单，折叠只留 32 DIP，重启保留卷帘状态，展开恢复原高。回执 `mounted=True DPI=96 header_glyph_fade=True MSAA_named_pushbuttons=True native_settings_menu=True collapse_restart_expand=True keyboard_focus_verified=False`。
- 同脚本测试独立预览中的实际 FenceSession，额外验证 Tab 依次聚焦两按钮、Enter 打开设置及恢复展开，重建格子后焦点回到同一动作。回执 `mounted=False DPI=96 header_glyph_fade=True MSAA_named_pushbuttons=True native_settings_menu=True collapse_restart_expand=True keyboard_focus_verified=True`。当前输入桌面无法读取物理指针，Explorer 桌面实机上的物理鼠标和激活后的键盘待复验。
- `fence-rollup.ps1`、`fence-tabs.ps1`、`fence-position.ps1`、`fence-context-menu.ps1 -InspectOnly` 均通过。原手动和自动折叠、4 DIP 贴边、零透明命中、标签切换及分离、标题移动、八向缩放、锁定和文件原生菜单回归通过。
