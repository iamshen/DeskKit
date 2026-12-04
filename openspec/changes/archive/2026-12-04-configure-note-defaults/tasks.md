# 任务

- [x] 1.1 设置、应用并重启读回便签默认配色与字号，独立验证原生窗口与 Native AOT。
- [x] 1.2 按 main 的真实归档证据更新 M4 层级、选屏与渲染的覆盖记录。

## 验收证据

- Windows 11 企业版 22631、.NET SDK 11.0.100。解决方案无构建警告和错误，45 项测试通过，App 与 CLI 的 win-x64 Native AOT 发布成功。
- `python -X utf8 -B tests/smoke/note-defaults.py` 验证非法配置回退、原生设置取消与保存、当前进程新建、真实蓝色像素、正文行高、原有便签持久化、单张便签单独覆盖与重启。
- `python -X utf8 -B tests/smoke/settings-navigation.py` 验证默认配色与字号的实际 MSAA 可访问名称、五页导航、键盘切换和关闭释放窗口。
- M4 父案核对便签、待办、月历的已归档实现和真 Windows 单屏验证，另保留跨 DPI、物理副屏、剪贴板和 Win+D 实机待验项。
