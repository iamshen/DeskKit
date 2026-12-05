## 1.0.12 默认单映射格

Windows 11 22631 真实 Explorer 安全挂载，隔离临时目录。主机与守护静置五秒的工作集逐轮为 21,147,648 / 21,299,200 / 21,172,224 B，均低于 23,000,000 B，分别高于优化目标 1,147,648 / 1,299,200 / 1,172,224 B。首次可用 205.03 / 197.02 / 200.21 ms，文件与目录冷暖新增、删除、完整图标的最大观测上界 192.91 / 194.93 / 190.95 ms，三轮均通过 200 ms。正常、强杀、正常退出后守护均返回 0，原有桌面图标偏好与图标状态均一致。原始字节哈希与各分项见 host-22631.jsonl。

user-installer.ps1 核对 1.0.12 正式 MSI 与便携 ZIP 的四个载荷完全一致，每用户元数据、升级与快捷方式、原生 CLI 和临时 SQLite 往返均通过。解压 ZIP 后执行 python -X utf8 -B tests/smoke/minimal-fence-residency.py --scope host --app <DeskKit.exe> --cli <deskkit-cli.exe> --rounds 3 --default-only --measure-refresh --output <新JSONL>，退出 0。本次主机运行使用安全挂载，不代替来宾中真实隐藏/恢复图标或 M5 四窗签核。
