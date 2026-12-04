# edge-hide-sensitivity Specification

## Purpose

用户可从原生外观设置页调整格子与工作区边缘之间的触发距离，使接近屏幕边缘的格子自动收起，并按当前显示器的缩放比例保留可供鼠标触发的窄条。

## Requirements

### Requirement: 可调整贴边触发距离
系统 SHALL 在设置中心外观页提供贴边隐藏触发距离，并在保存后应用于启用贴边隐藏的格子。

#### Scenario: 靠近但未紧贴边缘
- **WHEN** 格子距工作区左边界 6 DIP 且用户将触发距离从默认 1 DIP 设为 8 DIP
- **THEN** 鼠标离开后该格子收起至设计规定的 4 DIP 细条，重启后沿用所选距离。
