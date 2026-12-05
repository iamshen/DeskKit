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

### Requirement: 切换格子材质
DeskKit SHALL 在外观设置中支持在亚克力和半透明纯色之间切换，通过实际壁纸模糊实现亚克力效果并保留设计色。

#### Scenario: 保存亚克力材质
- **WHEN** 背景可用且用户在外观设置保存亚克力
- **THEN** 已开启的格子使用与显示位置对齐的模糊背景，标签、文本与图标保持清晰

#### Scenario: 使用纯色或无法读取壁纸
- **WHEN** 用户选择纯色或 Windows 壁纸不可用
- **THEN** 格子通过现有透明合成显示主题色

### Requirement: 首次可见帧的 Shell 图标

DeskKit SHALL 在首个画面提交可读取的正常 Shell 图标和名称，验收 SHALL 覆盖可见文件首帧、空白及折叠窗口，以及多个同时显示的格子。

#### Scenario: 空白或折叠格子
- **WHEN** 格子没有可以显示文件图标的区域或项目
- **THEN** 首帧无需启动图标读取进程

#### Scenario: 格子有可见文件
- **WHEN** 格子完成初次显示
- **THEN** 第一帧包含真实 Shell 图标和名称，图标读取器保留原空闲退出行为

### Requirement: 实验合成路径对照保留透明和末帧判据

评估桌面格子的替代原生合成路径时 SHALL 分别记录同尺寸独立探针的成对工作集、透明区窗口命中和释放绘图资源后的可见性。

#### Scenario: 两种合成路径呈现同一可重复画面
- **WHEN** 以相同像素输入比较当前合成和候选合成
- **THEN** 报告首次静置、更新、隐藏和释放的实际可用数据，并明确各环境的像素读回范围
