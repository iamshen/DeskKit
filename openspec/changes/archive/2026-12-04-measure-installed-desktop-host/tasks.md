# 验收任务
- [x] 从真实 x64 Native AOT 发布构建用户 MSI，在隔离 Windows Sandbox 完成安装及目录重定向。MSI 安装返回 0，Windows Known Folder 路径读回一致。
- [x] 验证常规入口的首次可用时刻与非空四窗共驻，关闭搜索及设置后记录实际工作集。三轮原始字节数及几何保存在 [JSONL](measurements-85ae037.jsonl)。
- [x] 确认两种退出路径均恢复 Shell 图标偏好与 Explorer 原生列表并释放守护。正常两轮、强杀一轮均通过。

- [x] 1278731 渲染器共享后的安装态复测。Windows Sandbox 22621 单屏 96 DPI，安装 MSI 1.0.2，独立配置，12 个临时桌面文件。三轮首次可用 457.93／273.30／278.71 ms，四窗可见且关闭搜索和设置后等待 5 秒，宿主与守护合计 28,160,000／27,496,448／27,344,896 B。正常退出、强杀、正常退出后恢复耗时依次为 88.64／64.80／82.96 ms，守护均退出 0。使用打包分支的候选 MSI（SHA-256 42adad1c0c4fd6e88191cfbde11f7934445f611f90c188536a11fcf2f358d767），四个运行文件与 1278731 便携包逐个哈希一致。25 MB 尚未达到。[三轮原始数据](measurements-1278731.jsonl)
- [x] f5b3f6e 正式安装同口径复测。Windows Sandbox 22621、96 DPI，三轮均验证实际接管、四窗不遮挡、首次可用与正常／强杀恢复。工作集、刷新像素与复现见[对照记录](delivery.md#f5b3f6e-同口径复测)和[三轮原始数据](measurements-f5b3f6e.jsonl)。四窗 25 MB 仍超限。
- [x] 64f6568 发布 MSI 在 Windows Sandbox 真安装三轮。12 组动态增删均通过，常规两轮及强杀一轮均恢复实际图标列表和原生偏好。 [验收](delivery.md#64f6568-发布-msi-复测)及[原始读数](measurements-64f6568.jsonl)已归档。
- [x] a54ed82 发布 MSI 在 Windows Sandbox 真安装三轮，冷/热文件与目录增删、首次可用与正常/强杀图标恢复均完成。见[验收](delivery.md#a54ed82-发布-msi-复测)及[三轮原始读数](measurements-a54ed82.jsonl)。四窗 25 MB 仍超限。
- [ ] 默认嵌入便签的实际点击编辑。当前正式安装读回鼠标命中 EDIT、键盘焦点仍在 Explorer；独立置顶下同一 EDIT 可物理输入并保存。见[焦点诊断](note-focus-64f6568.json)，修复另案跟踪。
