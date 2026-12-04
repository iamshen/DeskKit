## 1. 实现与验收

- [x] 1.1 原生设置及桌面显隐动作接线。
- [x] 1.2 系统注册、冲突、原窗显隐、重启与停用。
- [x] 1.3 Native AOT、已有快捷键回归及归档。

## 实测

- 以 ceb05f5 为基线，.NET SDK 11.0.100，Win-x64 Native AOT 发布退出 0，生成 7,058,432 字节 DeskKit.exe。
- `python -X utf8 -B tests/smoke/visibility-hotkey.py` 退出 0。Windows 真正占用配置后的组合键。向隔离格子宿主发送该热键消息，可隐藏并恢复两个原有格子 HWND；取消、键位冲突或配置文件占用、重启读回、清空停用与 Windows 释放均通过，测试布局字节保持一致。
- `python -X utf8 -B tests/smoke/note-hotkey.py` 退出 0。正常临时便携宿主同时注册显隐与便签组合，配置保持独立，正常退出释放两组组合键。正式宿主采用空布局，窗口显隐在隔离格子预览验证，未投递物理输入或改动用户桌面。
- Alt+X 注册与设置回归、五页导航、Core 46 项及 settings.json 示例 JSON 解析通过。
