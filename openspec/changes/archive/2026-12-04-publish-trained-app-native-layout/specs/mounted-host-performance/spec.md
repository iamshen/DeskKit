## ADDED Requirements

### Requirement: App win-x64 发布采用已验证的训练布局
DeskKit SHALL 在默认 App win-x64 Native AOT 发布中应用已完成真实安装对照的本机方法顺序，允许维护命令提供自定顺序或关闭默认顺序。

#### Scenario: 发布和复训
- **WHEN** 正常发布 win-x64 Native AOT App 或设置方法顺序覆盖
- **THEN** 使用对应顺序，并在维护验收时以同源 MSI 对照四窗驻留、冷启动、刷新与原生桌面恢复
