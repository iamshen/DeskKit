# 1.0.18 Everything
提交 test(search): verify Everything from the mounted portable host

Windows 11 22631，1.0.18 正式 ZIP，DeskKit.exe SHA256 E14255D2C03749BFE605CAA8BF47A9A9917E0D4E7034C2B5ADB678631C16F1EB，配套 CLI。python -X utf8 -B tests/smoke/quick-search.py --published-app <EXE> 分别附加 [六组参数](retest.txt)，全部退出 0。只改冒烟，复用 [AOT 发布物](../2026-12-21-verify-release-28cf5e1/sha256.txt)。

无参便携宿主零格子，真实系统注册及释放 Alt+X，直接投递 WM_HOTKEY，未全局模拟物理按键。删除重复托盘打开命令后，--mounted --everything 真实 Everything 查询唯一文件及不存在的名称，便携根 cache 中无 search-files.db。--mounted --files 禁用联动时验证 FTS5、中文文件名、改名删除、Explorer 选中和打开、便签待办、关闭与重开、桌面菜单命令。

预览模式使用隔离实例模拟缺席、不回包，二者均触发配置范围内的 FTS5。预览程序快捷方式和最近文档用临时目录验证优先级、去重、启动和定位。最初统一要求缓存目录存在导致[预览断言失败](regression.txt)，正常 Everything 命中时预览不必创建缓存根。仅便携宿主要求目录存在，两种模式都检查对应路径未生成降级库。以上未替代物理快捷键和默认真实个人目录实测。
