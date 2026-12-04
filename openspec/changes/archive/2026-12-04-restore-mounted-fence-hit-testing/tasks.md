# 桌面部件命中

父案 [M3 Shell 集成](../2026-12-04-deliver-shell-integration/tasks.md)。

- [x] 1. 修正同一 Explorer 父层内的自有交互窗口顺序。来宾原生列表显示时四窗回到 DefView 后，隐藏后恢复格子鼠标命中。
- [x] 2. Windows Sandbox 22621.3296 验证四窗命中、Edge 可信 Drop、前台应用覆盖、实际 Win+D 往返、透明空白命中及正常退出和强杀的图标恢复。
- [x] 3. Release 构建、49 项测试及双 Native AOT 发布通过。来宾使用 Progman，WorkerW 分支及 Win11 24H2+ 未取得实机覆盖。详见[交付证据](delivery.md)。
