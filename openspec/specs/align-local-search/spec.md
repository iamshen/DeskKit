# align-local-search Specification

## Purpose

让用户从键盘打开轻量搜索框，按需查看本机最近文档、应用、文件、便签和待办。无网络、无账号或外部搜索服务不可用时，保留本地查询与键盘操作。

## Requirements

### Requirement: 轻量快捷搜索与本地最近列表
DeskKit SHALL 空查询显示简洁输入框，按需展开结果。保留 Alt+X、自定义热键、本地最近和格内搜索，提供清晰的搜索范围切换。

#### Scenario: 快捷搜索
- **WHEN** 断网且未安装 Everything，用户按 Alt+X 输入短词、中文或文件名
- **THEN** 能检索本地数据，键盘选取、回车打开、Esc 关闭，输入框有可访问名称

#### Scenario: 最近与范围
- **WHEN** 用户从桌面打开最近列表或在映射格搜索
- **THEN** 最近仅展示本机可访问条目，格内查询默认限制在当前目录，切换全盘需明确操作
