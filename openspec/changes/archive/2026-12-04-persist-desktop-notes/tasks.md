- [x] 1.1 按基线实现便签与原图持久化，用不同原生进程验证重开、移动、回收站及恢复。
win-x64 AOT CLI 发布成功。python tests/smoke/note-storage.py 验证两张便签、两个并发原图副本按字节一致、写入失败清理、旧 NULL 字段、负坐标与显示器标识跨进程读回、回收及恢复。todo-storage.py 回归通过，Release 41/41。使用临时数据库及合成 PNG；未操作物理副屏或系统剪贴板。
