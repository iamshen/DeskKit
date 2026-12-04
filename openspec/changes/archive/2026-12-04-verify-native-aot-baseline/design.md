## Decisions
沿用 M1 父案任务 1.1 的空壳工程、PerMonitorV2 清单与原稿归档。发布验证采用标准 SDK 工具链，保留完整 Native AOT 分析与链接步骤。

## Risks / Trade-offs
主机需要 Visual Studio Installer 可识别的 MSVC x64/x86 组件及 Windows SDK。安装后从仓库根重跑三条命令。
