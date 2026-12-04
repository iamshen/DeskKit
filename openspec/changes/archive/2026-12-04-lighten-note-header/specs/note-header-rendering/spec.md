## ADDED Requirements

### Requirement: 便签标题栏仅初始化所需绘制资源
便签标题栏 SHALL 使用 Direct2D 绘制既有背景，且无需初始化 DirectWrite 文字格式。

#### Scenario: 新建便签
- **WHEN** 用户新建便签并显示标题栏
- **THEN** 标题栏以原颜色绘制，正文可编辑，无独立字体工厂开销。
