# desktop-fence-rendering Specification

## Purpose

把 DeskKit 管理的目录内容呈现为 Windows 桌面格子，让用户按现有布局浏览文件和文件夹，并在切换系统 DPI 或外观后保持可读。

## Requirements

### Requirement: 原生格子显示

格子 SHALL 采用 Direct2D 和 DirectWrite 绘制，并遵守 design-tokens.md 中的尺寸、字体、色板及透明度规则。

#### Scenario: 目录包含文件

- **WHEN** DeskKit 成功挂载桌面并取得目录内容
- **THEN** 格子显示标题、系统文件图标和文件名，按已选图标或列表视图排版

#### Scenario: 外观变化

- **WHEN** 主题、覆盖色板、透明度或窗口 DPI 发生变化
- **THEN** 格子以对应颜色、逻辑尺寸和透明度重绘，在 0% 时保留图标与名称

### Requirement: 静置绘制资源生命周期

DeskKit SHALL 在格子静置时释放可重建的绘制资源，并保留最后已呈现的帧。

#### Scenario: 格子空闲后再次交互

- **WHEN** 格子在呈现后保持静置，然后因交互或数据变动需要重绘
- **THEN** 格子保持可见并按需重建绘制资源，继续使用可用的 Direct2D 硬件目标
