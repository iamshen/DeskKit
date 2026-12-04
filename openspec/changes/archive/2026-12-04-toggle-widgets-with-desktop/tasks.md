# 验收

- [x] 设置默认、保存、取消、重开和旧布局兼容。
- [x] 正式 MSI 双击显示与隐藏，原窗口和内容恢复，正常/强杀退出后恢复 Explorer 图标。

Release 单测 55/55。desktop-double-click-settings.py 在预览和 --mounted 模式均通过。正式安装的 win-x64 Native AOT 在 Windows Sandbox 22621 单屏 96 DPI 下执行 desktop-double-click-sandbox.py --widgets，退出码 0。两轮原始输出见 windows-evidence.json。每轮在 Explorer 空白处发送鼠标输入，核对格子像素、组件 HWND 和位置、便签正文及原始文件。正常退出和强制结束后原生图标均恢复。未覆盖 24H2+ 或混合 DPI。
