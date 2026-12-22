# 细化设置中心六页表单布局

提案名称（英文）：2026-12-22-refine-settings-layout

创建日期：2026-12-22

## Why

现有设置六页的实拍显示快捷键输入、轻办公选项、格子设置和规则列表的分组方式、操作间隙尚不一致。只读目录看起来可以编辑，页面操作与全局保存按钮也缺少清楚的分区。

## What Changes

按照 DESIGN.md 细化设置中心内部布局，统一标签与控件起点、表单行与组间留白、主要和次要操作的位置。保留所有设置与原生控件语义。

## Capabilities

为 settings-page-navigation 增加六页内容排版要求，衔接现有的 polish-settings 提案。

## Impact

SettingsCenter.Pages.cs、SettingsCenter.Navigation.cs、SettingsCenter.cs、设计规范与前后实拍。
