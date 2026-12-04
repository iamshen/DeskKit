# 任务

- [x] 1.1 完成便签选区高亮，实测原生像素位置、与颜色组合、撤销、重启和导出。

## 验收证据

- Windows 11 企业版 22631 与 .NET SDK 11.0.100。解决方案构建无警告和错误，45 项测试通过，App 与 CLI 的 win-x64 Native AOT 发布成功。
- `python -X utf8 -B tests/smoke/note-preview.py` 检查跨折行的暖黄色真实像素与蓝色正文同时存在，滚到末端后保持高亮，原生菜单启用、取消、撤销以及重启保存原文通过。
- `python -X utf8 -B tests/smoke/note-image-export.py --markdown` 验证预览中由原生保存对话框导出的高亮、颜色和原图链接。`python -X utf8 -B tests/smoke/note-markdown.py` 复验原有格式、清单、撤销与重启。
