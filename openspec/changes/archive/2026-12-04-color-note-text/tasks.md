# 任务

- [x] 1.1 实现正文文字颜色菜单及持久化，完成 AOT、实际预览像素、撤销、导出和重启验证。

## 验收证据

- Windows 11 企业版 22631、.NET SDK 11.0.100。构建无警告及错误，44 项测试通过，App 与 CLI 的 win-x64 Native AOT 发布成功。
- `python -X utf8 -B tests/smoke/note-preview.py` 验证系统菜单给选区应用、更换和清除颜色，原生撤销，实际窗口捕获到主题蓝的像素以及重启读取带样式的原正文。
- `python -X utf8 -B tests/smoke/note-image-export.py --markdown` 验证处于预览时的原生导出，颜色标记与附件原图链接分别保留。
