# note-text-color Specification

## Purpose

便签选区可选用与窗口明暗主题适配的文字颜色，通过原生预览确认、调整或撤销。颜色以 Markdown 行内标记保存，并可随便签一并导出。

## Requirements

### Requirement: 调整便签选区文字颜色

桌面便签 SHALL 支持从正文格式菜单为选区选择文字颜色，支持更换、恢复默认及撤销。便签应通过 DirectWrite 预览所选颜色，并在保存、重启和 Markdown 导出时保留颜色源文。

#### Scenario: 修改选区颜色并重启

- **WHEN** 用户对选中正文应用颜色并打开预览
- **THEN** 预览以当前主题对应的文字色呈现选区
- **AND** 重启或导出后颜色标记仍保留
