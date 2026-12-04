# 保留便签截图原色

提案名称（英文）：2026-12-04-preserve-note-screenshot-colors

创建日期：2026-12-04

## Why

Windows Sandbox 的真实截图经 Ctrl+V 存入便签后出现行像素偏移。首个像素从 FF4500 变为 4169E1，而截图在剪贴板中可无损回读。

## What Changes

修正 Windows 自动合成的含重复 RGB 位掩码的 CF_DIBV5 到 BMP 的像素偏移。

## Capabilities

修改 desktop-note-windows。

## Impact

影响 App 便签剪贴板的位图文件头及 Windows 模拟隔离验收。
