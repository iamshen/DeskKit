# 原生映像布局对照

- [x] 1. 核对 Size 负例和本机 ILC 方法、数据布局入口。SDK 11.0.100 的响应文件包含 `--order`、`--method-layout:explicit` 和 `--file-layout:MethodOrder`，本地 PDB 已确认移动。
- [x] 2. 用实际启动和四窗轨迹生成诊断排序。同源双 AOT 成功，四轮未插桩的正式安全挂载、像素刷新与正常退出均成功。
- [x] 3. 归档原始读数。没有稳定的全功能驻留减量，保留现发布配置。已测 SQLite 兼容缺口，详见 [交付说明](delivery.md)。
