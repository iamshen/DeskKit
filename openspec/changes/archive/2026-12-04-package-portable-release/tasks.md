- [x] 生成并解压 ZIP，从带空格和中文的临时目录运行宿主、管道和 SQLite；验证守护程序及正常退出。

Windows 11 22631，SDK 11.0.100。python scripts/package-portable.py 从 App 与 CLI 原生发布输出生成 ZIP。python tests/smoke/portable-package.py publish/DeskKit-win-x64-portable.zip 从独立临时目录打开正常宿主，管道返回 Progman、isWindow=true、bottomLayer=true。data/cache 建在 EXE 旁，CLI 写入与读回中文待办，托盘打开待办及退出成功。随包原生守护通过 release、crash、corrupt、wrong-owner 四场景。
