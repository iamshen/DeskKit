- [x] 原图另存与取消，复核 AOT 和原生窗口。

Windows 11 22631，win-x64 Native AOT 发布通过。python -X utf8 -B tests/smoke/note-image-export.py 对隔离的 1024×480 PNG 在便签中放大，点击另存原图，分别取消和保存到临时中文文件名；取消无文件，保存结果与原图逐字节一致。
