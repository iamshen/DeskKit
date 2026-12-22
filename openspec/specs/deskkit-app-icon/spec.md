# deskkit-app-icon Specification

## Purpose

用户在资源管理器、托盘、开始菜单与系统安装列表中通过一致的图形及产品名识别 DeskKit，保留中文功能标签及原有用户数据。

## Requirements

### Requirement: 产品图标与显示名称
DeskKit SHALL 使用原创多尺寸应用图标，并将用户可见的产品名称统一为 DeskKit。

#### Scenario: 安装与启动
- **WHEN** 用户浏览应用文件、安装并启动
- **THEN** 主程序及托盘使用产品图形，安装列表和菜单显示 DeskKit，设置与数据路径不变

### Requirement: 自有窗口的产品图标
DeskKit SHALL 为自有窗口提供大小两种产品图标，为有标题窗口使用标准系统框架。无框桌面组件与搜索浮层保留工具窗口属性，消息框保留内容图标和原生按钮行为。

#### Scenario: 桌面和辅助窗口
- **WHEN** 打开组件、设置、编辑窗口或提示框
- **THEN** 窗口或窗口类提供产品图标，不为桌面组件增加任务栏按钮

#### Scenario: 公测更新
- **WHEN** 独立更新程序显示确认或结果
- **THEN** 更新程序文件及其对话框使用相同产品图标
