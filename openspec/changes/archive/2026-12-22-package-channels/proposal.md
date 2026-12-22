# 公测包管理器分发

## Why
用户需要通过常用 Windows 包管理器安装与升级 DeskKit。现有发布只提供独立下载，缺少渠道清单和来源识别，内置升级可能覆盖包管理器维护的文件。

## What Changes
复用公测产物生成三种清单，发布成功后分渠道提交，由包管理器管理升级。

## Capabilities
- package-channels

## Impact
Actions、发布脚本、MSI 来源标记、托盘更新入口与交付文档。
