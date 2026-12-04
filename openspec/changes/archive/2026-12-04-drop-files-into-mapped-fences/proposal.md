# 将文件拖入映射格

提案名称：2026-12-04-drop-files-into-mapped-fences
创建日期：2026-12-04

## Why
PRD §3.2 要求映射格同时接收拖入和拖出。M3 已交付标准 OLE 拖出；用户从 Explorer 或其他应用拖动文件到映射格时，需要 Windows Shell 将文件放入当前浏览目录。

## What Changes
为可用的映射格 HWND 注册标准 OLE 拖放目标。把原有系统数据对象传给正在浏览的实际目录的 Windows Shell 拖放目标。

## Capabilities
扩展 fence-mapping-navigation，补足文件拖入。

## Impact
映射格窗口与路径生命周期、Shell IDropTarget 以及隔离文件样本。
