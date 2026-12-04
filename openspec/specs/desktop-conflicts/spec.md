# desktop-conflicts Specification

## Purpose

在 DeskKit 开始使用 Windows 桌面宿主之前，识别当前会话中仍在运行的同类桌面整理工具。用户可先退出相关工具，再启动桌匣，避免两个程序同时管理原生桌面图标。

## Requirements

### Requirement: 桌面工具冲突检查

DeskKit SHALL 默认在正常启动路径开始操作桌面前检查当前会话中已识别的 WPS 桌面助手、腾讯桌面整理、酷呆桌面与 Stardock Fences。常规设置可保存启动检测开关。

#### Scenario: 当前会话中存在已识别的工具

- **WHEN** 检测启用且 DeskKit 发现该会话中的可识别桌面工具
- **THEN** 显示相关产品名，请用户先退出冲突软件，并结束本次启动
- **AND** 保持原生桌面图标状态与第三方进程状态

#### Scenario: 当前会话无已识别的工具

- **WHEN** 检测启用且 DeskKit 在该会话中未发现可识别桌面工具
- **THEN** 正常继续启动

#### Scenario: 用户关闭启动检测

- **WHEN** 用户在常规设置保存关闭启动检测并重新启动桌匣
- **THEN** 宿主继续启动且跳过该扫描

### Requirement: 启动时按会话筛选桌面冲突候选

DeskKit SHALL 优先筛选当前会话的已知桌面冲突进程及 Explorer，再按现有规则确认产品身份。进程快照或会话查询失效时 SHALL 继续执行既有扫描。

#### Scenario: 启动时运行多个无关进程
- **WHEN** 启用冲突检测且存在无关进程
- **THEN** 无关进程无需构建托管元数据，受支持产品与 Explorer 仍接受原有身份识别
