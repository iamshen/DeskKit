## ADDED Requirements

### Requirement: 发布包原图持久化证据
图片发布验收 SHALL 验证真实安装宿主的原始 PNG 附件字节。

#### Scenario: 从原生便签编辑器粘贴 PNG 并重开
- **WHEN** 用待发布的实际 MSI 粘贴原始测试 PNG
- **THEN** 原始附件 SHA-256 与测试 PNG 一致，重开后便签图像像素和窗口命中均可复核
