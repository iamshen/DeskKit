# 改善设置中心的视觉层级与缩放布局

提案名称（英文）：`2026-12-22-polish-settings`

创建日期：2026-12-22

## Why

设置中心六页的实拍显示导航、表单布局和按钮缺少视觉层级，部分控件在较高 DPI 下受限于创建时的原生默认尺寸。

## What Changes

统一设置各页的导航侧栏和操作区，区分当前页、分组标题与普通表单文字。按明确的对齐和留白调整常用、桌面整理、快捷搜索、关于及两个子页，并按窗口 DPI 更新自绘导航与下拉字段高度。

## Capabilities

修改 [settings-page-navigation](../../specs/settings-page-navigation/spec.md) 的设置窗布局和导航要求。

## Impact

改动限定 SettingsCenter.cs、SettingsCenter.Navigation.cs、SettingsCenter.Pages.cs，继续使用原生控件并保留现有设置、页导航、数据和保存流程。
