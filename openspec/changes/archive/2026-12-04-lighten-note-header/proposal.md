## Why
便签标题栏仅填充背景，却为每个窗口创建独立字体工厂和五种格式。长期开启的便签因此占用额外工作集。

## What Changes
保留 Direct2D 标题栏绘制，只为绘制文字的窗口创建 DirectWrite 资源。

## Capabilities
新增 note-header-rendering。

## Impact
Host 绘制初始化与便签。
