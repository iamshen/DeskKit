# 修正倒数日输入反馈

日期 2026-12-22

## Why

名称为空时可能泄露参数名，日期无效后焦点仍在保存。

## What Changes

倒数日保存时必须保留输入，按名称、日期顺序定位首个无效字段，显示可操作的中文提示并选中待改内容。

## Capabilities

### New Capabilities

- `fix-milestone-feedback` 修正倒数日输入反馈

## Impact

在月历模态窗口内做字段校验，保留存储层防线。修改输入后清除过期提示。
