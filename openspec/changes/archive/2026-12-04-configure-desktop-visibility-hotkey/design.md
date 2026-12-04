## Context

既有显隐动作保持当前格子窗口、映射和监听。新建便签组合键使用可选配置和先注册再保存的流程。

## Decisions

- 以 shortcuts.toggle_fences 保存可选组合，新装默认不注册。
- 显隐与便签使用各自的注册 ID 和同一机制，保留 Alt+X 的既有键位及布局字段。
- 使用隔离格子预览验证真实 Windows 注册和格子 HWND 显隐，保留 Explorer 的原始图标状态。
