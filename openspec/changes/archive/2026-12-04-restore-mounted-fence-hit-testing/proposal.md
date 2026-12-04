# 恢复桌面嵌入窗口的原生鼠标命中

提案名称（英文）：2026-12-04-restore-mounted-fence-hit-testing

创建日期：2026-12-04

## Why

沙盒正常接管后，已经隐藏原生列表的 SHELLDLL_DefView 仍拦截位于下方的格子输入。来自格子的真实拖放未抵达 Edge；仅提升该自有 HWND 后同一输入和文件均成功。

## What Changes

在 Explorer 原生列表确实隐藏时，将自有格子、便签、待办和月历交互子窗口放到空图标视图之前。原生列表显示时回到其下。底板挂载和图标恢复职责继续独立。

## Capabilities

修改 desktop-mount；验证 M3 原有 shell-file-drag 场景。

## Impact

Host 的 Explorer 自有子窗口顺序及正常便携 Sandbox 验收。
