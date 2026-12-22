## Context

保留公测数字版本和包含源码提交的完整产品版本。

## Decisions

从 App 的 MSBuild 属性生成原生资源，沿用现有编译工具。发布时核对最终 ZIP。

## Risks / Trade-offs

实测普通与公测构建，保留 CLI 文件名、Guard 入口及图标检查。
