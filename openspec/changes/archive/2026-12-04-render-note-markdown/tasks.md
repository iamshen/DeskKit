# 任务

- [x] 1.1 实现原生 Markdown 正文预览，验证格式、尺寸、滚动、保存、附件、重启和 Native AOT。

## 验收证据

- Windows 11 企业版 22631、.NET SDK 11.0.100。解决方案构建无警告和错误，43 项测试通过，App 与 CLI 的 win-x64 Native AOT 发布成功。
- `python -X utf8 -B tests/smoke/note-preview.py` 检查真实原生窗口中四种样式的像素差异、MSAA 静态正文、列表投影、滚动和字号、图片前后切换及重启读回。
- `python -X utf8 -B tests/smoke/note-markdown.py`、`python -X utf8 -B tests/smoke/note-image-export.py --markdown`、`python -X utf8 -B tests/smoke/note-font-size.py` 复验源文选区、撤销、附件链接和原图、预览时导出、12～20 px 字号与独立便签持久化。
