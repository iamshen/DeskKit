- [x] 验证便签删除及重启后恢复。

Windows 11 22631，win-x64 Native AOT 发布通过。python -X utf8 -B tests/smoke/note-recycle.py 从原生系统菜单命令立即回收刚刚编辑的便签；原生程序重启后，在回收站列表按恢复按钮，原正文、相同 ID 与 SQLite 软删除标志均验证通过。
