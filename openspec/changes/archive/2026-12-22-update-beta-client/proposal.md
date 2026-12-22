# 公测更新

## Why
已打包的安装版或便携版需要更新时需要可重复、可核验的交付流程。

## What Changes
自动及手动检查 GitHub 公测版，只在确认后下载校验并升级重启。

## Capabilities
### New Capabilities
- update-beta-client

## Impact
托盘延迟启动独立 CLI 副本。固定来源、资产名称与 SHA-256。MSI 使用原生升级，便携版仅替换四个程序文件，失败恢复。
