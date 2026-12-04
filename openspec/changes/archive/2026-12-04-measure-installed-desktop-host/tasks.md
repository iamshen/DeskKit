# 验收任务
- [x] 从真实 x64 Native AOT 发布构建用户 MSI，在隔离 Windows Sandbox 完成安装及目录重定向。MSI 安装返回 0，Windows Known Folder 路径读回一致。
- [x] 验证常规入口的首次可用时刻与非空四窗共驻，关闭搜索及设置后记录实际工作集。三轮原始字节数及几何保存在 [JSONL](measurements-85ae037.jsonl)。
- [x] 确认两种退出路径均恢复 Shell 图标偏好与 Explorer 原生列表并释放守护。正常两轮、强杀一轮均通过。
