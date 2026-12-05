## ADDED Requirements

### Requirement: 正式安装图文四窗分阶段归因

DeskKit SHALL 能在同源 MSI 的普通安装入口分别记录单格、文本四窗及真实图片便签四窗的工作集，并保留主要映像模块和私有、映射页的阶段采样。

#### Scenario: 图文四窗复用同一个安装
- **WHEN** 在隔离 Windows 来宾依次测量单格、文字和 PNG 图片便签
- **THEN** 先采原始总量，再归类宿主与守护的实际驻留，并验证真实控件、像素和桌面恢复
