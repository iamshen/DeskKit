## ADDED Requirements

### Requirement: 发行升级按实际安装复验
DeskKit SHALL 通过真实每用户安装验证版本替换和原有资料持续可读。

#### Scenario: 在已使用的旧版上安装新版
- **WHEN** 已经在旧版创建轻办公数据、布局、设置和图片便签，再执行同一产品系列的新版 MSI
- **THEN** 安装指向新版载荷，原有资料能够按正常入口和原生窗口再次打开。
