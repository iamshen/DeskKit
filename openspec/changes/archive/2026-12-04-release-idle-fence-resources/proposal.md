# 释放格子静置绘制资源

提案名称（英文）：2026-12-04-release-idle-fence-resources
创建日期：2026-12-04

## Why

格子独立预览的空闲工作集已超过 DeskKit 25 MB 产品目标。系统合成会保留上一帧，持续持有无需使用的 GPU 与像素资源会消耗后续功能的内存预算。

## What Changes

以同一隔离预览复现并度量空闲工作集，缩短待命绘制资源的实际生命周期，验证保留窗口和交互时依旧使用硬件 Direct2D。

## Capabilities

修改 desktop-fence-rendering。

## Impact

涉及 Host 渲染生命周期及 Windows 测量脚本。真实产品整体预算还应计入其余常驻功能和恢复守护。
