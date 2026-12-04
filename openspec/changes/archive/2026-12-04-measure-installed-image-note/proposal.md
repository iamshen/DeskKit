# 测量安装态图片便签的四窗组合

提案名称：2026-12-04-measure-installed-image-note
创建日期：2026-12-04

## Why
既有图片复验覆盖独立便签，正式安装四窗性能记录使用文本便签。需要以 PRD 代表性的截图配合文件格、待办和月历测量真实组合。

## What Changes
固定发布 1471a7a，在同一隔离 Windows Sandbox 交替运行文本对照和图片便签，核对原图、实际显示矩形、工作集、启动、增删与守护恢复。

## Capabilities
- mounted-host-performance
