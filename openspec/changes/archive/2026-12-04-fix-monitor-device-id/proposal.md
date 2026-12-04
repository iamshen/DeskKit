# 修复布局显示器设备名识别

提案名称（英文）：`2026-12-04-fix-monitor-device-id`

创建日期：2026-12-04

## Why

Native AOT 读取显示器设备名时发生截断，有效显示器快照因而被当作离线快照。

## What Changes

按 Win32 Unicode 结构读取完整设备名，供格子布局按设备匹配及写入。

## Capabilities

新增 `layout-monitor-identity`。

## Impact

影响 Host 枚举显示器的设备字段。回归通过隔离 Native AOT 程序比较产品枚举与系统调用输出。
